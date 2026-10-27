using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Queries.GetBlockDetails;

public sealed record GetBlockDetailsQuery(Guid BlockId) : IRequest<BlockDetailsDto?>;

public sealed class GetBlockDetailsQueryHandler(IBlockRepository blocks)
    : IRequestHandler<GetBlockDetailsQuery, BlockDetailsDto?>
{
    public async Task<BlockDetailsDto?> Handle(GetBlockDetailsQuery request, CancellationToken cancellationToken)
    {
        var block = await blocks.GetByIdAsync(request.BlockId, cancellationToken);
        if (block is null) return null;

        return new BlockDetailsDto(
            block.Id,
            block.Code,
            block.Type,
            block.OddBayCount,
            block.RowCount,
            block.MaxTier,
            block.IsVirtual,
            block.VirtualCapacity,
            block.Slots.Select(slot => new YardSlotDto(
                slot.Position.ToString(),
                slot.IsOccupied,
                slot.ContainerId,
                slot.OccupiedSize,
                slot.ReservedForMovementId is not null,
                slot.ReservedForMovementId)).ToList());
    }
}

