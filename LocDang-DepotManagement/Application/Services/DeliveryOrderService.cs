using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Orders;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Common;
using LocDang_DepotManagement.Application.DTOs.Orders;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class DeliveryOrderService(
    IDeliveryOrderRepository orders,
    ILineOperatorRepository lineOperators,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : IDeliveryOrderService
{
    public async Task<PagedResult<DeliveryOrderSummaryDto>> SearchAsync(Guid? lineOperatorId, string? customerTaxCode, string? status, CancellationToken ct = default)
    {
        var items = await orders.ListAsync(ct);
        if (lineOperatorId is not null) items = items.Where(order => order.LineOperatorId == lineOperatorId).ToList();
        if (!string.IsNullOrWhiteSpace(customerTaxCode)) items = items.Where(order => order.Customer.TaxCode.Contains(customerTaxCode.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(status)) items = items.Where(order => order.Status.ToString().Contains(status.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        return new PagedResult<DeliveryOrderSummaryDto>(items.Select(ToSummary).ToList(), 1, items.Count, items.Count);
    }

    public async Task<DeliveryOrderDetailsDto?> GetAsync(Guid orderId, CancellationToken ct = default)
    {
        var order = await orders.GetByIdAsync(orderId, ct);
        return order is null ? null : ToDetails(order);
    }

    public async Task<DeliveryOrderSummaryDto> CreateAsync(DeliveryOrderCreateRequest request, CancellationToken ct = default)
    {
        if (request.Items is null || request.Items.Count == 0)
            throw new DomainException(ErrorCodes.InvalidValue, "Lệnh giao hàng phải chứa ít nhất một mục.");

        var lineOperator = await lineOperators.GetByIdAsync(request.LineOperatorId, ct);
        if (lineOperator is null) throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy hãng khai thác (Line Operator).");

        var order = DeliveryOrder.Create(
            Customer.Create(request.CustomerTaxCode, request.CustomerName),
            request.OrderNumber,
            request.LineOperatorId,
            request.ExpiryDate,
            VesselVoyage.Create(request.Vessel, request.Voyage));

        foreach (var item in request.Items)
            order.AddItem(item.ContainerType, item.ContainerSize, item.Quantity);

        await orders.AddAsync(order, ct);
        await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Create, nameof(DeliveryOrder), order.Id.ToString(), "Delivery order created", null, JsonSerializer.Serialize(new { order.OrderNumber }), null, clock.UtcNow), ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ToSummary(order);
    }

    public async Task<DeliveryOrderSummaryDto?> UpdateAsync(Guid orderId, DeliveryOrderUpdateRequest request, CancellationToken ct = default)
    {
        var order = await orders.GetForUpdateAsync(orderId, ct);
        if (order is null) return null;
        var oldValues = JsonSerializer.Serialize(new { order.Customer.TaxCode, order.Customer.Name, order.ExpiryDate, order.Status });
        order.UpdateDetails(
            Customer.Create(request.CustomerTaxCode, request.CustomerName),
            request.ExpiryDate,
            VesselVoyage.Create(request.Vessel, request.Voyage),
            request.Items.Select(item => (item.ContainerType, item.ContainerSize, item.Quantity)));
        orders.Update(order);
        var newValues = JsonSerializer.Serialize(new { order.Customer.TaxCode, order.Customer.Name, order.ExpiryDate, order.Status });
        await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Update, nameof(DeliveryOrder), order.Id.ToString(), "Delivery order updated", oldValues, newValues, null, clock.UtcNow), ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ToSummary(order);
    }

    public async Task<DeliveryOrderSummaryDto?> CancelAsync(Guid orderId, CancellationToken ct = default)
    {
        var order = await orders.GetByIdAsync(orderId, ct);
        if (order is null) return null;
        var oldStatus = order.Status;
        order.Cancel();
        orders.Update(order);
        await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Update, nameof(DeliveryOrder), order.Id.ToString(), "Delivery order cancelled", JsonSerializer.Serialize(new { Status = oldStatus }), JsonSerializer.Serialize(new { order.Status }), null, clock.UtcNow), ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ToSummary(order);
    }

    public async Task<(int ReleasedQuantity, int TotalQuantity, DeliveryOrderSummaryDto Summary)?> GetStatusAsync(Guid orderId, CancellationToken ct = default)
    {
        var order = await orders.GetByIdAsync(orderId, ct);
        if (order is null) return null;
        var total = order.Items.Sum(item => item.Quantity);
        var released = order.Items.Sum(item => item.ReleasedQuantity);
        return (released, total, ToSummary(order));
    }

    private static DeliveryOrderSummaryDto ToSummary(DeliveryOrder order) =>
        new(order.Id, order.OrderNumber, order.LineOperatorId, order.Customer.TaxCode, order.Customer.Name, order.ExpiryDate, order.ExportVesselVoyage.Vessel, order.ExportVesselVoyage.Voyage, order.Status, order.Items.Sum(i => i.Quantity), order.Items.Sum(i => i.ReleasedQuantity));

    private static DeliveryOrderDetailsDto ToDetails(DeliveryOrder order) =>
        new(order.Id, order.OrderNumber, order.LineOperatorId, order.Customer.TaxCode, order.Customer.Name, order.ExpiryDate, order.ExportVesselVoyage.Vessel, order.ExportVesselVoyage.Voyage, order.Status,
            order.Items.Select(i => new DeliveryOrderItemDto(i.ContainerType, i.ContainerSize, i.Quantity, i.ReleasedQuantity)).ToList());
}
