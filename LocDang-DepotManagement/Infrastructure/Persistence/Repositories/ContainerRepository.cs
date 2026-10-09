using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Repositories;

public sealed class ContainerRepository(AppDbContext db)
    : Repository<Container>(db), IContainerRepository
{
    public override async Task<IReadOnlyList<Container>> ListAsync(CancellationToken ct = default) =>
        await Db.Containers.AsNoTracking().Include(c => c.Stays)
            .OrderBy(c => c.Number)
            .ToListAsync(ct);

    public override async Task<Container?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await Db.Containers.AsNoTracking().Include(c => c.Stays)
            .SingleOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Container?> FindByNumberAsync(string containerNumber, CancellationToken ct = default)
    {
        if (!ContainerNumber.TryParse(containerNumber, out var number)) return null;
        return await Db.Containers.Include(c => c.Stays)
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Number == number, ct);
    }

    public async Task<Container?> GetForUpdateByNumberAsync(string containerNumber, CancellationToken ct = default) =>
        await Db.Containers
            .FromSqlInterpolated($"SELECT * FROM [Containers] WITH (UPDLOCK, HOLDLOCK) WHERE [ContainerNumber] = {containerNumber.Trim().ToUpperInvariant()}")
            .Include(container => container.Stays)
            .SingleOrDefaultAsync(ct);

    public async Task<bool> ExistsByNumberAsync(string containerNumber, CancellationToken ct = default)
    {
        if (!ContainerNumber.TryParse(containerNumber, out var number)) return false;
        return await Db.Containers.AsNoTracking().AnyAsync(c => c.Number == number, ct);
    }

    public async Task<IReadOnlyList<Container>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0) return [];
        return await Db.Containers.AsNoTracking()
            .Where(container => ids.Contains(container.Id))
            .OrderBy(container => container.Number)
            .ToListAsync(ct);
    }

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
            .Include(c => c.Stays)
            .Where(c => c.Stays.Any(stay =>
                stay.Status == StayStatus.InYard &&
                stay.CurrentPosition != null &&
                stay.CurrentPosition.BlockCode == blockCode.Trim().ToUpper()))
            .OrderBy(c => c.Number)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
    }

    public async Task<Container?> GetAtPositionAsync(
        string blockCode, int bay, int row, int tier, CancellationToken ct = default) =>
        await Db.Containers.AsNoTracking()
            .Include(c => c.Stays)
            .SingleOrDefaultAsync(c => c.Stays.Any(stay =>
                stay.Status == StayStatus.InYard &&
                stay.CurrentPosition != null &&
                stay.CurrentPosition.BlockCode == blockCode.Trim().ToUpper() &&
                stay.CurrentPosition.Bay == bay &&
                stay.CurrentPosition.Row == row &&
                stay.CurrentPosition.Tier == tier), ct);

    public async Task<int> AssignSlotsAsync(
        IReadOnlyCollection<Guid> slotIds, Guid containerId, ContainerSize size,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(slotIds);
        if (slotIds.Count == 0 || containerId == Guid.Empty) return 0;
        var distinctSlotIds = slotIds.Distinct().ToArray();
        if (distinctSlotIds.Length != slotIds.Count) return 0;

        return await Db.YardSlots
            .Where(s => distinctSlotIds.Contains(s.Id) && !s.IsOccupied && s.ReservedForMovementId == null)
            .Where(_ => Db.YardSlots.Count(candidate => distinctSlotIds.Contains(candidate.Id)) == distinctSlotIds.Length)
            .Where(_ => !Db.YardSlots.Any(candidate =>
                distinctSlotIds.Contains(candidate.Id) &&
                (candidate.IsOccupied || candidate.ReservedForMovementId != null)))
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
