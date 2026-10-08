using CleanArchitecture.Domain.Entities.Orders;
using CleanArchitecture.Domain.Constants.Enums;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IDeliveryOrderRepository : IRepository<DeliveryOrder>
{
    Task<DeliveryOrder?> GetForUpdateAsync(Guid id, CancellationToken ct = default);
    Task<bool> RegisterReleaseAtomicallyAsync(Guid orderId, ContainerType type, ContainerSize size, DateOnly today, CancellationToken ct = default);
    Task<DeliveryOrder?> FindByOrderNumberAsync(
        string orderNumber,
        CancellationToken ct = default);
    Task<IReadOnlyList<DeliveryOrder>> ListEffectiveAsync(
        Guid? lineOperatorId,
        string? customerTaxCode,
        string? vessel,
        string? voyage,
        DateOnly asOfDate,
        int page,
        int pageSize,
        CancellationToken ct = default);
    Task<bool> TryRegisterReleaseAsync(
        Guid itemId,
        CancellationToken ct = default);
}
