using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Repositories;

public sealed class ContainerRepository(AppDbContext db)
    : Repository<Container>(db), IContainerRepository
{
    public override async Task<Container?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await Db.Containers.AsNoTracking().Include(c => c.OpenStay)
            .SingleOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Container?> FindByNumberAsync(string containerNumber, CancellationToken ct = default) =>
        await Db.Containers.Include(c => c.OpenStay)
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Number.Value == containerNumber.Trim().ToUpper(), ct);

    public async Task<bool> ExistsByNumberAsync(string containerNumber, CancellationToken ct = default) =>
        await Db.Containers.AsNoTracking()
            .AnyAsync(c => c.Number.Value == containerNumber.Trim().ToUpper(), ct);

    public async Task<ContainerStay?> GetOpenStayAsync(Guid containerId, CancellationToken ct = default) =>
        await Db.ContainerStays.AsNoTracking()
            .SingleOrDefaultAsync(s => EF.Property<Guid>(s, "ContainerId") == containerId && //"ContainerId" is the shadow property name for the foreign key in ContainerStay entity
                s.Status != StayStatus.Released, ct);

    public async Task<bool> HasOpenStayAsync(Guid containerId, CancellationToken ct = default) =>
        await Db.ContainerStays.AsNoTracking()
            .AnyAsync(s => EF.Property<Guid>(s, "ContainerId") == containerId &&
                s.Status != StayStatus.Released, ct);

    public async Task<IReadOnlyList<Container>> GetInYardByBlockAsync(
        string blockCode, int page, int pageSize, CancellationToken ct = default)
    {
        ValidatePage(page, pageSize);
        return await Db.Containers.AsNoTracking()
            .Include(c => c.OpenStay)
            .Where(c => c.OpenStay != null &&
                c.OpenStay.Status == StayStatus.InYard &&
                c.OpenStay.CurrentPosition != null &&
                c.OpenStay.CurrentPosition.BlockCode == blockCode.Trim().ToUpper())
            .OrderBy(c => c.Number.Value)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
    }

    public async Task<Container?> GetAtPositionAsync(
        string blockCode, int bay, int row, int tier, CancellationToken ct = default) =>
        await Db.Containers.AsNoTracking()
            .Include(c => c.OpenStay)
            .SingleOrDefaultAsync(c => c.OpenStay != null &&
                c.OpenStay.Status == StayStatus.InYard &&
                c.OpenStay.CurrentPosition != null &&
                c.OpenStay.CurrentPosition.BlockCode == blockCode.Trim().ToUpper() &&
                c.OpenStay.CurrentPosition.Bay == bay &&
                c.OpenStay.CurrentPosition.Row == row &&
                c.OpenStay.CurrentPosition.Tier == tier, ct);

    public async Task<int> AssignSlotsAsync(
        IReadOnlyCollection<Guid> slotIds, Guid containerId, ContainerSize size,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(slotIds);
        if (slotIds.Count == 0 || containerId == Guid.Empty) return 0;
        var distinctSlotIds = slotIds.Distinct().ToArray();
        if (distinctSlotIds.Length != slotIds.Count) return 0;

        return await Db.YardSlots
            .Where(s => distinctSlotIds.Contains(s.Id) && !s.IsOccupied)
            .Where(_ => Db.YardSlots.Count(candidate => distinctSlotIds.Contains(candidate.Id)) == distinctSlotIds.Length)
            .Where(_ => !Db.YardSlots.Any(candidate =>
                distinctSlotIds.Contains(candidate.Id) && candidate.IsOccupied))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.IsOccupied, true)
                .SetProperty(s => s.ContainerId, containerId)
                .SetProperty(s => s.OccupiedSize, size), ct);
    }

    private static void ValidatePage(int page, int pageSize)
    {
        if (page < 1 || pageSize < 1) throw new ArgumentOutOfRangeException();
    }
}
