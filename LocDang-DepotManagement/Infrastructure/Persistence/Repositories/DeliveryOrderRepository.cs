using CleanArchitecture.Domain.Entities.Orders;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Repositories;

public sealed class DeliveryOrderRepository(AppDbContext db)
    : Repository<DeliveryOrder>(db), IDeliveryOrderRepository
{
    public async Task<DeliveryOrder?> FindByOrderNumberAsync(
        string orderNumber, CancellationToken ct = default) =>
        await Db.DeliveryOrders.AsNoTracking()
            .Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.OrderNumber == orderNumber.Trim(), ct);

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
