using LocDang_DepotManagement.Application.DTOs.Yards;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IYardService
{
    Task<IReadOnlyList<BlockSummaryDto>> ListBlocksAsync(CancellationToken ct = default);
    Task<BlockDetailsDto?> GetBlockAsync(Guid blockId, CancellationToken ct = default);
    Task<BlockSummaryDto> CreateBlockAsync(BlockSummaryDto request, CancellationToken ct = default);
    Task<BlockSummaryDto?> UpdateBlockAsync(Guid blockId, BlockSummaryDto request, CancellationToken ct = default);
    Task<bool> DeleteBlockAsync(Guid blockId, CancellationToken ct = default);
    Task<IReadOnlyList<YardSlotDto>> ListLocationsAsync(Guid blockId, CancellationToken ct = default);
    Task<YardSlotDto?> GetLocationAsync(Guid blockId, int bay, int row, int tier, CancellationToken ct = default);
}
