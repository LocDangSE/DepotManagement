using CleanArchitecture.Domain.Entities.Movements;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Relocations.Queries.GetPendingRelocation;

public sealed record GetPendingRelocationQuery(string ContainerNo) : IRequest<MovementDto?>;

public sealed class GetPendingRelocationQueryHandler(
    IContainerRepository containers,
    IMovementRepository movements)
    : IRequestHandler<GetPendingRelocationQuery, MovementDto?>
{
    public async Task<MovementDto?> Handle(GetPendingRelocationQuery query, CancellationToken cancellationToken)
    {
        var container = await containers.FindByNumberAsync(query.ContainerNo, cancellationToken);
        if (container is null) return null;
        var movement = await movements.GetPendingAsync(container.Id, cancellationToken);
        return movement is null ? null : ToDto(movement);
    }

    private static MovementDto ToDto(ContainerMovement movement) =>
        new(movement.Id, movement.ContainerId, movement.Status, movement.SourcePosition.ToString(), movement.TargetPosition.ToString(), movement.CreatedAt, movement.CompletedAt);
}

