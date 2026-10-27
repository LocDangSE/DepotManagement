using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Movements;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Relocations.Commands.CreateRelocation;

public sealed record CreateRelocationCommand(string ContainerNo, RelocationRequest Request, string? IpAddress = null)
    : IRequest<MovementDto>;

public sealed class CreateRelocationCommandHandler(
    IContainerRepository containers,
    IBlockRepository blocks,
    IMovementRepository movements,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : IRequestHandler<CreateRelocationCommand, MovementDto>
{
    public async Task<MovementDto> Handle(CreateRelocationCommand command, CancellationToken cancellationToken)
    {
        var containerNo = command.ContainerNo;
        var request = command.Request;
        var ipAddress = command.IpAddress;

        var container = await containers.FindByNumberAsync(containerNo, cancellationToken)
            ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
        var stay = container.OpenStay
            ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container không có lượt lưu bãi (Stay) đang hoạt động.");
        if (stay.CurrentPosition is null)
            throw new DomainException(ErrorCodes.BusinessRule12, "Container chưa có vị trí hiện tại trong bãi.");

        var source = stay.CurrentPosition;
        if (source.IsVirtual)
            throw new DomainException(ErrorCodes.BusinessRule13, "Container đã ở trong một block ảo.");
        if (!string.Equals(request.ContainerNumber, containerNo, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(request.FromBlockCode, source.BlockCode, StringComparison.OrdinalIgnoreCase) ||
            request.FromBay != source.Bay || request.FromRow != source.Row || request.FromTier != source.Tier)
            throw new DomainException(ErrorCodes.BusinessRule13, "Vị trí nguồn đảo chuyển không khớp với vị trí hiện tại của container.");

        var target = YardPosition.Create(request.ToBlockCode, request.ToBay, request.ToRow, request.ToTier);
        var sourceBlock = await blocks.FindByCodeAsync(source.BlockCode, cancellationToken)
            ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy block nguồn.");
        var targetBlock = await blocks.FindByCodeAsync(target.BlockCode, cancellationToken)
            ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy block đích.");
        var virtualBlocks = (await blocks.ListAsync(cancellationToken))
            .Where(block => block.IsVirtual && block.CanAccept(container.Size))
            .OrderBy(block => block.Code)
            .ToArray();
        if (virtualBlocks.Length == 0)
            throw new DomainException(ErrorCodes.BusinessRule13, "Không có block ảo nào còn đủ sức chứa để đảo chuyển.");

        var movement = ContainerMovement.Create(container.Id, source, target, clock.UtcNow);
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var currentContainer = await containers.GetForUpdateByNumberAsync(containerNo, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
            var currentStay = currentContainer.OpenStay
                ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container không có lượt lưu bãi (Stay) đang hoạt động.");
            if (currentStay.Status == StayStatus.Released || currentStay.CurrentPosition != source)
                throw new DomainException(ErrorCodes.BusinessRule13, "Vị trí container đã thay đổi; vui lòng tải lại trước khi đảo chuyển.");

            var blockIds = new[] { sourceBlock.Id, targetBlock.Id }
                .Concat(virtualBlocks.Select(block => block.Id))
                .Distinct()
                .Order()
                .ToArray();
            var lockedBlocks = new Dictionary<Guid, Block>();
            foreach (var blockId in blockIds)
                lockedBlocks.Add(blockId, await blocks.GetForUpdateAsync(blockId, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy block đảo chuyển."));

            var lockedSource = lockedBlocks[sourceBlock.Id];
            var lockedTarget = lockedBlocks[targetBlock.Id];
            if (lockedSource.GetBlockingSlots(source, currentContainer.Size, currentContainer.Id).Count > 0)
                throw new DomainException(ErrorCodes.BusinessRule13, "Các container đang chồng phía trên phải được đảo chuyển trước khi di chuyển.");

            var virtualBlock = virtualBlocks
                .Select(block => lockedBlocks[block.Id])
                .FirstOrDefault(block =>
                    block.IsVirtual &&
                    block.CanAccept(currentContainer.Size) &&
                    (block.VirtualCapacity is null || block.VirtualContainerIds.Count < block.VirtualCapacity))
                ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không có block ảo nào còn đủ sức chứa để đảo chuyển.");
            var virtualPosition = YardPosition.Virtual(virtualBlock.Code);

            lockedTarget.Reserve(movement.Id, currentContainer.Size, target, currentContainer.Id);
            lockedSource.Vacate(currentContainer.Id);
            virtualBlock.Occupy(currentContainer.Id, currentContainer.Size, virtualPosition);
            currentContainer.Relocate(virtualPosition);
            blocks.Update(lockedSource);
            blocks.Update(lockedTarget);
            blocks.Update(virtualBlock);
            containers.Update(currentContainer);
            await movements.AddAsync(movement, token);
            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Relocate, nameof(ContainerMovement), movement.Id.ToString(), "Relocation requested", JsonSerializer.Serialize(new { Position = source.ToString() }), JsonSerializer.Serialize(new { Position = target.ToString() }), ipAddress, clock.UtcNow),
                token);
        }, cancellationToken);

        return ToDto(movement);
    }

    private static MovementDto ToDto(ContainerMovement movement) =>
        new(movement.Id, movement.ContainerId, movement.Status, movement.SourcePosition.ToString(), movement.TargetPosition.ToString(), movement.CreatedAt, movement.CompletedAt);
}

