using CleanArchitecture.Domain;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Queries.GetLocation;

public sealed record GetLocationQuery(Guid BlockId, int Bay, int Row, int Tier) : IRequest<YardSlotDto?>;

public sealed class GetLocationQueryHandler(IBlockRepository blocks)
    : IRequestHandler<GetLocationQuery, YardSlotDto?>
{
    public async Task<YardSlotDto?> Handle(GetLocationQuery request, CancellationToken cancellationToken)
    {
        var block = await blocks.GetByIdAsync(request.BlockId, cancellationToken);
        if (block is null) return null;
        if (block.IsVirtual) throw new DomainException(ErrorCodes.InvalidValue, "Block ảo không có vị trí vật lý.");

        var position = YardPosition.Create(block.Code, request.Bay, request.Row, request.Tier);
        if (request.Bay > block.MaxOddBay || request.Row > block.RowCount || request.Tier > block.MaxTier)
            throw new DomainException(ErrorCodes.InvalidValue, "Vị trí nằm ngoài phạm vi của block.");

        var slot = block.Slots.SingleOrDefault(item => item.Position.Equals(position));
        return slot is null
            ? new YardSlotDto(position.ToString(), false, null, null, false, null)
            : new YardSlotDto(position.ToString(), slot.IsOccupied, slot.ContainerId, slot.OccupiedSize, slot.ReservedForMovementId is not null, slot.ReservedForMovementId);
    }
}

