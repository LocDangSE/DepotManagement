using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Queries.ListBlockLocations;

public sealed record ListBlockLocationsQuery(Guid BlockId) : IRequest<IReadOnlyList<YardSlotDto>>;

public sealed class ListBlockLocationsQueryHandler(IBlockRepository blocks)
    : IRequestHandler<ListBlockLocationsQuery, IReadOnlyList<YardSlotDto>>
{
    public async Task<IReadOnlyList<YardSlotDto>> Handle(ListBlockLocationsQuery request, CancellationToken cancellationToken)
    {
        var block = await blocks.GetByIdAsync(request.BlockId, cancellationToken);
        if (block is null) return [];

        return block.Slots.Select(slot => new YardSlotDto(
            slot.Position.ToString(),
            slot.IsOccupied,
            slot.ContainerId,
            slot.OccupiedSize,
            slot.ReservedForMovementId is not null,
            slot.ReservedForMovementId)).ToList();
    }
}

