using LocDang_DepotManagement.Application.DTOs.Yards;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IYardService
{
    Task<IReadOnlyList<BlockSummaryDto>> ListBlocksAsync(string? type = null, string? search = null, CancellationToken ct = default);
    Task<BlockDetailsDto?> GetBlockAsync(Guid blockId, CancellationToken ct = default);
    Task<BlockSummaryDto> CreateBlockAsync(BlockSummaryDto request, CancellationToken ct = default);
    Task<BlockSummaryDto?> UpdateBlockAsync(Guid blockId, BlockSummaryDto request, CancellationToken ct = default);
    Task<bool> DeleteBlockAsync(Guid blockId, CancellationToken ct = default);
    Task<IReadOnlyList<YardSlotDto>> ListLocationsAsync(Guid blockId, CancellationToken ct = default);
    Task<YardSlotDto?> GetLocationAsync(Guid blockId, int bay, int row, int tier, CancellationToken ct = default);
    Task<IReadOnlyList<BlockContainerDto>> ListVirtualBlockContainersAsync(Guid blockId, CancellationToken ct = default);
    Task<YardSummaryDto> GetSummaryAsync(CancellationToken ct = default);
    Task<YardSlotDto> PlaceContainerAsync(YardPlacementRequest request, string? ipAddress = null, CancellationToken ct = default);
}
