using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Yard;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Repositories;

public sealed class BlockRepository(AppDbContext db)
    : Repository<Block>(db), IBlockRepository
{
    public async Task<Block?> FindByCodeAsync(string blockCode, CancellationToken ct = default) =>
        await Db.Blocks.AsNoTracking().SingleOrDefaultAsync(
            b => b.Code == blockCode.Trim().ToUpper(), ct);

    public async Task<IReadOnlyList<Block>> ListByTypeAsync(
        BlockType type, CancellationToken ct = default) =>
        await Db.Blocks.AsNoTracking().Where(b => b.Type == type)
            .OrderBy(b => b.Code).ToListAsync(ct);

    public async Task<IReadOnlyList<YardSlot>> GetPlacementCandidatesAsync(
        string blockCode, int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1) throw new ArgumentOutOfRangeException();
        var code = blockCode.Trim().ToUpper();
        var slots = Db.YardSlots.AsNoTracking()
            .Where(s => s.Position.BlockCode == code &&
                !s.Position.IsVirtual &&
                !s.IsOccupied);

        // A valid 40ft pair is fixed by bay groups (1,3), (5,7), (9,11), ...
        // A candidate preserves capacity when its fixed pair is already broken
        // or when it is the final unpaired bay in the block.
        return await slots
            .OrderByDescending(s => !Db.YardSlots.Any(pairMate =>
                pairMate.Position.BlockCode == code &&
                !pairMate.Position.IsVirtual &&
                pairMate.Position.Row == s.Position.Row &&
                pairMate.Position.Tier == s.Position.Tier &&
                pairMate.Position.Bay ==
                    (s.Position.Bay % 4 == 1
                        ? s.Position.Bay + 2
                        : s.Position.Bay - 2) &&
                !pairMate.IsOccupied))
            .ThenByDescending(s => Db.YardSlots.Any(adj =>
                adj.Position.BlockCode == code &&
                !adj.Position.IsVirtual &&
                adj.IsOccupied &&
                adj.OccupiedSize == ContainerSize.Feet20 &&
                adj.Position.Row == s.Position.Row &&
                adj.Position.Tier == s.Position.Tier &&
                (adj.Position.Bay == s.Position.Bay - 2 ||
                 adj.Position.Bay == s.Position.Bay + 2)))
            .ThenBy(s => s.Position.Tier).ThenBy(s => s.Position.Bay)
            .ThenBy(s => s.Position.Row)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<YardSlot>> GetSlotsByBaysAsync(
        string blockCode, IReadOnlyCollection<int> bays, int row, int tier,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(bays);
        var code = blockCode.Trim().ToUpper();
        return await Db.YardSlots.AsNoTracking()
            .Where(s => s.Position.BlockCode == code &&
                bays.Contains(s.Position.Bay) &&
                s.Position.Row == row && s.Position.Tier == tier)
            .OrderBy(s => s.Position.Bay).ToListAsync(ct);
    }
}
