using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Yard;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IBlockRepository : IRepository<Block>
{
    Task<Block?> GetForUpdateAsync(Guid id, CancellationToken ct = default);
    Task<Block?> FindByCodeAsync(string blockCode, CancellationToken ct = default);
    Task<IReadOnlyList<Block>> ListByTypeAsync(BlockType type, CancellationToken ct = default);
    Task<IReadOnlyList<YardSlot>> GetPlacementCandidatesAsync(
        string blockCode,
        int page,
        int pageSize,
        CancellationToken ct = default);
    Task<IReadOnlyList<YardSlot>> GetSlotsByBaysAsync(
        string blockCode,
        IReadOnlyCollection<int> bays,
        int row,
        int tier,
        CancellationToken ct = default);
    Task<IReadOnlyList<Block>> SearchBlocksAsync(
        string? type,
        string? search,
        CancellationToken ct = default);
}
