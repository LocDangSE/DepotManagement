using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Commands.PlaceContainer;

public sealed record PlaceContainerCommand(YardPlacementRequest Request, string? IpAddress = null)
    : IRequest<YardSlotDto>;

public sealed class PlaceContainerCommandHandler(
    IBlockRepository blocks,
    IContainerRepository containers,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : IRequestHandler<PlaceContainerCommand, YardSlotDto>
{
    public async Task<YardSlotDto> Handle(PlaceContainerCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var ipAddress = command.IpAddress;

        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.BlockCode))
            throw new DomainException(ErrorCodes.InvalidValue, "Mã block là bắt buộc.");

        var blockSnapshot = await blocks.FindByCodeAsync(request.BlockCode, cancellationToken)
            ?? throw new KeyNotFoundException($"Không tìm thấy block {request.BlockCode}.");

        if (blockSnapshot.IsVirtual)
            throw new DomainException(ErrorCodes.BusinessRule04, "Không thể đặt container trực tiếp vào block ảo bằng tọa độ slot.");

        var containerNumber = request.ContainerNumber?.Trim().ToUpperInvariant()
            ?? throw new DomainException(ErrorCodes.InvalidValue, "Số container là bắt buộc.");

        var container = await containers.FindByNumberAsync(containerNumber, cancellationToken)
            ?? throw new KeyNotFoundException($"Không tìm thấy container {containerNumber}.");

        YardSlotDto? resultSlot = null;

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var block = await blocks.GetForUpdateAsync(blockSnapshot.Id, token)
                ?? throw new KeyNotFoundException($"Không tìm thấy block {request.BlockCode}.");

            var lockedContainer = await containers.GetForUpdateByNumberAsync(containerNumber, token)
                ?? throw new KeyNotFoundException($"Không tìm thấy container {containerNumber}.");

            if (!block.CanAccept(lockedContainer.Size))
                throw new DomainException(ErrorCodes.BusinessRule01, "Block không thể tiếp nhận kích thước container này.");

            var position = YardPosition.Create(block.Code, request.Bay, request.Row, request.Tier);

            int[] checkBays = lockedContainer.Size == ContainerSize.Feet20
                ? [position.Bay]
                : [BayPair.FromEvenBay(position.Bay).FirstOddBay, BayPair.FromEvenBay(position.Bay).SecondOddBay];

            if (checkBays.Any(b => !block.IsSlotFree(YardPosition.Create(block.Code, b, position.Row, position.Tier))))
                throw new DomainException("SLOT_ALREADY_OCCUPIED", "Vị trí đã bị chiếm.");

            block.Occupy(lockedContainer.Id, lockedContainer.Size, position);

            var slotIds = GetSlotIds(block, lockedContainer.Size, position);
            if (await containers.AssignSlotsAsync(slotIds, lockedContainer.Id, lockedContainer.Size, token) != slotIds.Count)
                throw new DomainException("SLOT_ALREADY_OCCUPIED", "Vị trí đã bị chiếm bởi tác vụ khác.");

            var now = clock.UtcNow;
            if (lockedContainer.OpenStay is null || lockedContainer.OpenStay.Status == StayStatus.Released)
            {
                lockedContainer.GateIn(lockedContainer.OwnerId, ContainerGrade.A, lockedContainer.Condition, TransportInfo.Create(TransportKind.Truck, "YARD-PLACE", now));
            }
            lockedContainer.PlaceAt(position);

            containers.Update(lockedContainer);
            blocks.Update(block);

            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]",
                    AuditAction.GateIn, nameof(Container), lockedContainer.Id.ToString(), $"Container placed at {position}",
                    null, JsonSerializer.Serialize(new { Position = position.ToString() }), ipAddress, now),
                token);

            resultSlot = new YardSlotDto(position.ToString(), true, lockedContainer.Id, lockedContainer.Size);
        }, cancellationToken);

        return resultSlot!;
    }

    private static List<Guid> GetSlotIds(Block block, ContainerSize size, YardPosition position)
    {
        int[] bays = size == ContainerSize.Feet20
            ? [position.Bay]
            : [BayPair.FromEvenBay(position.Bay).FirstOddBay, BayPair.FromEvenBay(position.Bay).SecondOddBay];

        var ids = block.Slots
            .Where(slot => bays.Contains(slot.Position.Bay) &&
                slot.Position.Row == position.Row &&
                slot.Position.Tier == position.Tier)
            .Select(slot => slot.Id)
            .ToList();

        if (ids.Count != bays.Length)
            throw new DomainException(ErrorCodes.BusinessRule04, "Một hoặc nhiều slot vật lý bị thiếu trong block.");

        return ids;
    }
}

