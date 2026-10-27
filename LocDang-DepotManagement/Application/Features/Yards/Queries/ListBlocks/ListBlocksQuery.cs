using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Queries.ListBlocks;

public sealed record ListBlocksQuery(string? Type = null, string? Search = null)
    : IRequest<IReadOnlyList<BlockSummaryDto>>;

public sealed class ListBlocksQueryHandler(IBlockRepository blocks)
    : IRequestHandler<ListBlocksQuery, IReadOnlyList<BlockSummaryDto>>
{
    public async Task<IReadOnlyList<BlockSummaryDto>> Handle(ListBlocksQuery request, CancellationToken cancellationToken)
    {
        var items = await blocks.SearchBlocksAsync(request.Type, request.Search, cancellationToken);
        return items.Select(block => new BlockSummaryDto(
            block.Id,
            block.Code,
            block.Type,
            block.OddBayCount,
            block.RowCount,
            block.MaxTier,
            block.IsVirtual,
            block.VirtualCapacity,
            block.Slots.Count,
            block.Slots.Count(slot => slot.IsOccupied)
        )).ToList();
    }
}

