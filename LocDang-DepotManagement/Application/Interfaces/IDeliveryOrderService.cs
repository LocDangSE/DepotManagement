using LocDang_DepotManagement.Application.DTOs.Common;
using LocDang_DepotManagement.Application.DTOs.Orders;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IDeliveryOrderService
{
    Task<PagedResult<DeliveryOrderSummaryDto>> SearchAsync(Guid? lineOperatorId, string? customerTaxCode, string? status, CancellationToken ct = default);
    Task<DeliveryOrderDetailsDto?> GetAsync(Guid orderId, CancellationToken ct = default);
    Task<DeliveryOrderSummaryDto> CreateAsync(DeliveryOrderCreateRequest request, CancellationToken ct = default);
    Task<DeliveryOrderSummaryDto?> UpdateAsync(Guid orderId, DeliveryOrderUpdateRequest request, CancellationToken ct = default);
    Task<DeliveryOrderSummaryDto?> CancelAsync(Guid orderId, CancellationToken ct = default);
    Task<(int ReleasedQuantity, int TotalQuantity, DeliveryOrderSummaryDto Summary)?> GetStatusAsync(Guid orderId, CancellationToken ct = default);
}
