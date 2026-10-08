using CleanArchitecture.Domain.Entities.Orders;
using CleanArchitecture.Domain.Constants.Enums;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Repositories;

public sealed class DeliveryOrderRepository(AppDbContext db)
    : Repository<DeliveryOrder>(db), IDeliveryOrderRepository
{
    public async Task<DeliveryOrder?> GetForUpdateAsync(Guid id, CancellationToken ct = default) =>
        await Db.DeliveryOrders.Include(order => order.Items)
            .SingleOrDefaultAsync(order => order.Id == id, ct);

    public async Task<bool> RegisterReleaseAtomicallyAsync(
        Guid orderId, ContainerType type, ContainerSize size, DateOnly today,
        CancellationToken ct = default)
    {
        var released = await Db.DeliveryOrderItems
            .Where(item => EF.Property<Guid>(item, "DeliveryOrderId") == orderId &&
                item.ContainerType == type &&
                item.ContainerSize == size &&
                item.ReleasedQuantity < item.Quantity &&
                Db.DeliveryOrders.Any(order => order.Id == orderId &&
                    order.Status == DeliveryOrderStatus.Active &&
                    order.ExpiryDate >= today))
            .OrderBy(item => item.Id)
            .Take(1)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.ReleasedQuantity, item => item.ReleasedQuantity + 1), ct);
        if (released != 1) return false;

        await Db.DeliveryOrders
            .Where(order => order.Id == orderId &&
                order.Status == DeliveryOrderStatus.Active &&
                !order.Items.Any(item => item.ReleasedQuantity < item.Quantity))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(order => order.Status, DeliveryOrderStatus.Closed), ct);
        return true;
    }

    public override async Task<DeliveryOrder?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await Db.DeliveryOrders.AsNoTracking()
            .Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.Id == id, ct);

    public async Task<DeliveryOrder?> FindByOrderNumberAsync(
        string orderNumber, CancellationToken ct = default) =>
        await Db.DeliveryOrders.AsNoTracking()
            .Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.OrderNumber == orderNumber.Trim(), ct);


/// <summary>
/// Lists effective delivery orders based on the provided filters and pagination parameters.    
/// </summary>
    public async Task<IReadOnlyList<DeliveryOrder>> ListEffectiveAsync(
        Guid? lineOperatorId, string? customerTaxCode, string? vessel, string? voyage,
        DateOnly asOfDate, int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1) throw new ArgumentOutOfRangeException();
        var query = Db.DeliveryOrders.AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.ExpiryDate >= asOfDate);
        if (lineOperatorId is not null) query = query.Where(o => o.LineOperatorId == lineOperatorId);
        if (!string.IsNullOrWhiteSpace(customerTaxCode))
            query = query.Where(o => o.Customer.TaxCode == customerTaxCode.Trim());
        if (!string.IsNullOrWhiteSpace(vessel))
            query = query.Where(o => o.ExportVesselVoyage.Vessel == vessel.Trim());
        if (!string.IsNullOrWhiteSpace(voyage))
            query = query.Where(o => o.ExportVesselVoyage.Voyage == voyage.Trim());
        return await query.OrderBy(o => o.ExpiryDate).ThenBy(o => o.OrderNumber)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
    }

    public async Task<bool> TryRegisterReleaseAsync(Guid itemId, CancellationToken ct = default) =>
        await Db.DeliveryOrderItems
            .Where(i => i.Id == itemId && i.ReleasedQuantity < i.Quantity)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(i => i.ReleasedQuantity, i => i.ReleasedQuantity + 1), ct) == 1;
}
