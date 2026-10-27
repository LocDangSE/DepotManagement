using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Lifecycle.Commands.GateIn;

public sealed record GateInCommand(GateInRequest Request, string? IpAddress = null)
    : IRequest<LifecycleSummaryDto>;

public sealed class GateInCommandHandler(
    IContainerRepository containers,
    IBlockRepository blocks,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : IRequestHandler<GateInCommand, LifecycleSummaryDto>
{
    public async Task<LifecycleSummaryDto> Handle(GateInCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var ipAddress = command.IpAddress;

        var initialContainer = await containers.FindByNumberAsync(request.ContainerNumber, cancellationToken)
            ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");

        if (initialContainer.OpenStay is not null && initialContainer.OpenStay.Status != StayStatus.Released)
            throw new DomainException(ErrorCodes.BusinessRule12, "Container đã có một lượt lưu bãi (Stay) đang hoạt động.");

        var suppliedCoordinates = new[] { request.Bay, request.Row, request.Tier }.Count(value => value.HasValue);
        if (suppliedCoordinates is not 0 and not 3)
            throw new DomainException(ErrorCodes.InvalidValue, "Bay, row và tier phải được cung cấp đồng thời.");
        if (suppliedCoordinates == 3 && request.BlockId is null)
            throw new DomainException(ErrorCodes.InvalidValue, "BlockId là bắt buộc khi chỉ định vị trí bãi cụ thể.");

        var candidates = request.BlockId is null
            ? await blocks.ListAsync(cancellationToken)
            : [await blocks.GetByIdAsync(request.BlockId.Value, cancellationToken) ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy block xếp dỡ.")];
        var eligibleBlocks = candidates
            .Where(block => !block.IsVirtual && block.CanAccept(initialContainer.Size))
            .OrderBy(block => block.Type == BlockType.Mixed)
            .ThenBy(block => block.Code)
            .ToArray();
        var inbound = TransportInfo.Create(request.Inbound.Kind, request.Inbound.Reference, request.Inbound.OccurredOn);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var allocationConflict = false;
            foreach (var candidate in eligibleBlocks)
            {
                var placedContainer = false;
                try
                {
                    await unitOfWork.ExecuteInTransactionAsync(async token =>
                    {
                        var container = await containers.GetForUpdateByNumberAsync(request.ContainerNumber, token)
                            ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
                        if (container.OpenStay is { Status: not StayStatus.Released })
                            throw new DomainException(ErrorCodes.BusinessRule12, "Container đã có một lượt lưu bãi (Stay) đang hoạt động.");

                        var block = await blocks.GetForUpdateAsync(candidate.Id, token);
                        if (block is null || block.IsVirtual || !block.CanAccept(container.Size))
                            return;

                        var position = suppliedCoordinates == 3
                            ? YardPosition.Create(block.Code, request.Bay!.Value, request.Row!.Value, request.Tier!.Value)
                            : block.FindAvailablePosition(container.Size);
                        if (position is null) return;

                        block.Occupy(container.Id, container.Size, position);
                        var slotIds = GetSlotIds(block, container.Size, position);
                        if (await containers.AssignSlotsAsync(slotIds, container.Id, container.Size, token) != slotIds.Count)
                        {
                            allocationConflict = true;
                            return;
                        }

                        var now = clock.UtcNow;
                        container.GateIn(
                            request.LineOperatorId,
                            request.Grade,
                            request.Condition,
                            inbound);
                        container.PlaceAt(position);
                        await auditLogs.AddAsync(
                            AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]",
                                AuditAction.GateIn, nameof(Container), container.Id.ToString(), "Gate in",
                                null, null, ipAddress, now),
                            token);
                        placedContainer = true;
                    }, cancellationToken);
                }
                catch (DomainException ex) when (ex.ErrorCode == ErrorCodes.BusinessRule10)
                {
                    allocationConflict = true;
                }

                if (placedContainer)
                {
                    var result = await containers.FindByNumberAsync(request.ContainerNumber, cancellationToken);
                    return ToSummary(result
                        ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container sau khi Gate-In."));
                }
            }

            if (!allocationConflict) break;
        }

        throw new DomainException(
            ErrorCodes.BusinessRule10,
            "Không tìm thấy slot xếp dỡ hợp lệ sau khi kiểm tra lại block. Vui lòng chọn block khác hoặc thử lại.");
    }

    private static IReadOnlyList<Guid> GetSlotIds(Block block, ContainerSize size, YardPosition position)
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

    private static LifecycleSummaryDto ToSummary(Container container) =>
        new(container.Number.Value, container.OpenStay?.Grade ?? ContainerGrade.A, container.Condition, container.OpenStay?.CurrentPosition?.ToString(), container.OpenStay is not null && container.OpenStay.Status != StayStatus.Released, null);
}

