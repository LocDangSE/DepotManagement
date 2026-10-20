using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Yard;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Repositories;

public sealed class BlockRepository(AppDbContext db)
    : Repository<Block>(db), IBlockRepository
{
    public async Task<Block?> GetForUpdateAsync(Guid id, CancellationToken ct = default) =>
        await Db.Blocks
            .FromSqlInterpolated($"SELECT * FROM [Blocks] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}")
            .AsNoTracking()
            .Include(block => block.Slots)
            .SingleOrDefaultAsync(block => block.Id == id, ct);

    public override async Task<Block?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await Db.Blocks.AsNoTracking()
            .Include(block => block.Slots)
            .SingleOrDefaultAsync(block => block.Id == id, ct);

    public override async Task<IReadOnlyList<Block>> ListAsync(CancellationToken ct = default) =>
        await Db.Blocks.AsNoTracking()
            .Include(block => block.Slots)
            .ToListAsync(ct);

    public async Task<Block?> FindByCodeAsync(string blockCode, CancellationToken ct = default) =>
        await Db.Blocks.AsNoTracking().Include(block => block.Slots).SingleOrDefaultAsync(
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
        return await Db.YardSlots.AsNoTracking()
            .Where(s => s.Position.BlockCode == code &&
                !s.Position.IsVirtual &&
                !s.IsOccupied)
            .OrderByDescending(s => Db.YardSlots.Any(adj =>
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

    public async Task<IReadOnlyList<Block>> SearchBlocksAsync(
        string? type, string? search, CancellationToken ct = default)
    {
        var query = Db.Blocks.AsNoTracking().Include(block => block.Slots).AsQueryable();

        if (!string.IsNullOrWhiteSpace(type))
        {
            if (string.Equals(type, "Virtual", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(b => b.IsVirtual);
            }
            else if (Enum.TryParse<BlockType>(type, true, out var blockType))
            {
                query = query.Where(b => b.Type == blockType && !b.IsVirtual);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(b => b.Code.Contains(term));
        }

        return await query.OrderBy(b => b.Code).ToListAsync(ct);
    }
}
