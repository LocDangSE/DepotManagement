using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Movements;
using CleanArchitecture.Domain.Entities.Yard;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Relocations.Commands.CompleteRelocation;

public sealed record CompleteRelocationCommand(string ContainerNo, Guid MovementId, string? IpAddress = null)
    : IRequest<MovementDto?>;

public sealed class CompleteRelocationCommandHandler(
    IContainerRepository containers,
    IBlockRepository blocks,
    IMovementRepository movements,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : IRequestHandler<CompleteRelocationCommand, MovementDto?>
{
    public async Task<MovementDto?> Handle(CompleteRelocationCommand command, CancellationToken cancellationToken)
    {
        var containerNo = command.ContainerNo;
        var movementId = command.MovementId;
        var ipAddress = command.IpAddress;

        var movement = await movements.GetByIdAsync(movementId, cancellationToken);
        if (movement is null) return null;
        var container = await containers.FindByNumberAsync(containerNo, cancellationToken)
            ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
        if (movement.ContainerId != container.Id)
            throw new DomainException(ErrorCodes.BusinessRule13, "Lượt di chuyển không thuộc về container này.");

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var currentContainer = await containers.GetForUpdateByNumberAsync(containerNo, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
            var currentStay = currentContainer.OpenStay
                ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container không có lượt lưu bãi (Stay) đang hoạt động.");
            var currentMovement = await movements.GetByIdAsync(movementId, token)
                ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy thông tin di chuyển.");
            if (currentMovement.ContainerId != currentContainer.Id ||
                currentStay.Status == StayStatus.Released ||
                currentStay.CurrentPosition is not { IsVirtual: true } virtualPosition ||
                currentMovement.Status != MovementStatus.Pending)
                throw new DomainException(ErrorCodes.BusinessRule13, "Container không ở trạng thái chờ đảo chuyển này.");

            var sourceSnapshot = await blocks.FindByCodeAsync(virtualPosition.BlockCode, token)
                ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy block ảo nguồn.");
            var targetSnapshot = await blocks.FindByCodeAsync(currentMovement.TargetPosition.BlockCode, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy block đích.");
            var lockedBlocks = new Dictionary<Guid, Block>();
            foreach (var blockId in new[] { sourceSnapshot.Id, targetSnapshot.Id }.Distinct().Order())
                lockedBlocks.Add(blockId, await blocks.GetForUpdateAsync(blockId, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy block đảo chuyển."));
            var sourceBlock = lockedBlocks[sourceSnapshot.Id];
            var targetBlock = lockedBlocks[targetSnapshot.Id];

            sourceBlock.Vacate(currentContainer.Id);
            targetBlock.Occupy(currentContainer.Id, currentContainer.Size, currentMovement.TargetPosition, currentMovement.Id);
            currentContainer.Relocate(currentMovement.TargetPosition);
            currentMovement.Complete(clock.UtcNow);
            blocks.Update(sourceBlock);
            blocks.Update(targetBlock);
            containers.Update(currentContainer);
            movements.Update(currentMovement);
            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Relocate, nameof(ContainerMovement), currentMovement.Id.ToString(), "Relocation completed", JsonSerializer.Serialize(new { Position = currentMovement.SourcePosition.ToString() }), JsonSerializer.Serialize(new { Position = currentMovement.TargetPosition.ToString() }), ipAddress, clock.UtcNow),
                token);
        }, cancellationToken);

        var updatedMovement = await movements.GetByIdAsync(movementId, cancellationToken);
        return updatedMovement is null ? null : ToDto(updatedMovement);
    }

    private static MovementDto ToDto(ContainerMovement movement) =>
        new(movement.Id, movement.ContainerId, movement.Status, movement.SourcePosition.ToString(), movement.TargetPosition.ToString(), movement.CreatedAt, movement.CompletedAt);
}

