using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Lifecycle.Commands.GateOut;

public sealed record GateOutCommand(GateOutRequest Request, string? IpAddress = null)
    : IRequest<LifecycleSummaryDto>;

public sealed class GateOutCommandHandler(
    IContainerRepository containers,
    IBlockRepository blocks,
    IDeliveryOrderRepository orders,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : IRequestHandler<GateOutCommand, LifecycleSummaryDto>
{
    public async Task<LifecycleSummaryDto> Handle(GateOutCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var ipAddress = command.IpAddress;

        var initialContainer = await containers.FindByNumberAsync(request.ContainerNumber, cancellationToken)
            ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
        var initialStay = initialContainer.OpenStay ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container không có lượt lưu bãi (Stay) đang hoạt động.");
        var initialOrder = await orders.GetByIdAsync(request.DeliveryOrderId, cancellationToken)
            ?? throw new DomainException(ErrorCodes.BusinessRule07, "Không tìm thấy lệnh giao hàng.");
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (!initialOrder.CanRelease(initialContainer, today))
            throw new DomainException(ErrorCodes.BusinessRule07, "Lệnh giao hàng không thể Release container này.");

        var outbound = TransportInfo.Create(request.Outbound.Kind, request.Outbound.Reference, request.Outbound.OccurredOn);
        LifecycleSummaryDto? result = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var container = await containers.GetForUpdateByNumberAsync(request.ContainerNumber, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
            var stay = container.OpenStay;
            if (stay is null || stay.Status == StayStatus.Released)
                throw new DomainException(ErrorCodes.BusinessRule12, "Container không có lượt lưu bãi (Stay) đang hoạt động.");
            var order = await orders.GetByIdAsync(request.DeliveryOrderId, token)
                ?? throw new DomainException(ErrorCodes.BusinessRule07, "Không tìm thấy lệnh giao hàng.");
            if (!order.CanRelease(container, today))
                throw new DomainException(ErrorCodes.BusinessRule07, "Lệnh giao hàng không thể Release container này.");

            if (stay.CurrentPosition is { } currentPosition)
            {
                var blockSnapshot = await blocks.FindByCodeAsync(currentPosition.BlockCode, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule12, "Không tìm thấy block hiện tại của container.");
                var block = await blocks.GetForUpdateAsync(blockSnapshot.Id, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule12, "Không tìm thấy block hiện tại của container.");
                if (!currentPosition.IsVirtual &&
                    block.GetBlockingSlots(currentPosition, container.Size, container.Id).Count > 0)
                    throw new DomainException(ErrorCodes.BusinessRule13, "Các container đang chồng phía trên phải được đảo chuyển trước khi Gate-Out.");

                block.Vacate(container.Id);
                blocks.Update(block);
            }

            if (!await orders.RegisterReleaseAtomicallyAsync(order.Id, container.Type, container.Size, today, token))
                throw new DomainException(ErrorCodes.BusinessRule07, "Số lượng trong lệnh giao hàng đã hết hoặc không thể Release thêm.");

            container.Release(request.DeliveryOrderId, outbound);
            containers.Update(container);
            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.GateOut, nameof(Container), container.Id.ToString(), "Gate out", null, null, ipAddress, clock.UtcNow),
                token);
            result = ToSummary(container);
        }, cancellationToken);

        return result!;
    }

    private static LifecycleSummaryDto ToSummary(Container container) =>
        new(container.Number.Value, container.OpenStay?.Grade ?? ContainerGrade.A, container.Condition, container.OpenStay?.CurrentPosition?.ToString(), container.OpenStay is not null && container.OpenStay.Status != StayStatus.Released, null);
}

