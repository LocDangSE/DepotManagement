using System.Text.Json;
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

namespace LocDang_DepotManagement.Application.Features.Lifecycle.Commands.MoveContainer;

public sealed record MoveContainerCommand(string ContainerNo, MoveRequest Request, string? IpAddress = null)
    : IRequest<LifecycleSummaryDto?>;

public sealed class MoveContainerCommandHandler(
    IContainerRepository containers,
    IBlockRepository blocks,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : IRequestHandler<MoveContainerCommand, LifecycleSummaryDto?>
{
    public async Task<LifecycleSummaryDto?> Handle(MoveContainerCommand command, CancellationToken cancellationToken)
    {
        var containerNo = command.ContainerNo;
        var request = command.Request;
        var ipAddress = command.IpAddress;

        if (await containers.FindByNumberAsync(containerNo, cancellationToken) is null) return null;
        var targetSnapshot = await blocks.FindByCodeAsync(request.BlockCode, cancellationToken)
            ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy block đích.");

        LifecycleSummaryDto? result = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var container = await containers.GetForUpdateByNumberAsync(containerNo, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
            var stay = container.OpenStay ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container không có lượt lưu bãi (Stay) đang hoạt động.");
            var sourcePosition = stay.CurrentPosition
                ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container chưa có vị trí hiện tại trong bãi.");
            var sourceSnapshot = await blocks.FindByCodeAsync(sourcePosition.BlockCode, token)
                ?? throw new DomainException(ErrorCodes.BusinessRule12, "Không tìm thấy block hiện tại của container.");

            var lockedBlocks = new Dictionary<Guid, Block>();
            foreach (var blockId in new[] { sourceSnapshot.Id, targetSnapshot.Id }.Distinct().Order())
                lockedBlocks.Add(blockId, await blocks.GetForUpdateAsync(blockId, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule12, "Không tìm thấy block xếp dỡ phù hợp."));

            var sourceBlock = lockedBlocks[sourceSnapshot.Id];
            var targetBlock = lockedBlocks[targetSnapshot.Id];
            if (sourceBlock.GetBlockingSlots(sourcePosition, container.Size, container.Id).Count > 0)
                throw new DomainException(ErrorCodes.BusinessRule13, "Các container đang chồng phía trên phải được đảo chuyển trước khi di chuyển.");

            var targetPosition = YardPosition.Create(targetBlock.Code, request.Bay, request.Row, request.Tier);
            blocks.Update(sourceBlock);
            sourceBlock.Vacate(container.Id);
            targetBlock.Occupy(container.Id, container.Size, targetPosition);
            blocks.Update(targetBlock);
            container.Relocate(targetPosition);
            containers.Update(container);
            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Move, nameof(Container), container.Id.ToString(), "Container moved", JsonSerializer.Serialize(new { Position = sourcePosition.ToString() }), JsonSerializer.Serialize(new { Position = targetPosition.ToString() }), ipAddress, clock.UtcNow),
                token);
            result = ToSummary(container);
        }, cancellationToken);

        return result;
    }

    private static LifecycleSummaryDto ToSummary(Container container) =>
        new(container.Number.Value, container.OpenStay?.Grade ?? ContainerGrade.A, container.Condition, container.OpenStay?.CurrentPosition?.ToString(), container.OpenStay is not null && container.OpenStay.Status != StayStatus.Released, null);
}

