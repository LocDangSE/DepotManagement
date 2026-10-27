using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Queries.ListVirtualBlockContainers;

public sealed record ListVirtualBlockContainersQuery(Guid BlockId) : IRequest<IReadOnlyList<BlockContainerDto>>;

public sealed class ListVirtualBlockContainersQueryHandler(
    IBlockRepository blocks,
    IContainerRepository containers)
    : IRequestHandler<ListVirtualBlockContainersQuery, IReadOnlyList<BlockContainerDto>>
{
    public async Task<IReadOnlyList<BlockContainerDto>> Handle(ListVirtualBlockContainersQuery request, CancellationToken cancellationToken)
    {
        var block = await blocks.GetByIdAsync(request.BlockId, cancellationToken);
        if (block is null) return [];

        if (!block.IsVirtual)
        {
            var occupiedContainerIds = block.Slots
                .Where(s => s.IsOccupied && s.ContainerId.HasValue)
                .Select(s => s.ContainerId!.Value)
                .Distinct()
                .ToList();

            if (occupiedContainerIds.Count == 0) return [];
            var physicalContainers = await containers.GetByIdsAsync(occupiedContainerIds, cancellationToken);
            return physicalContainers.Select(c => new BlockContainerDto(
                c.Id,
                c.Number.Value,
                c.Size,
                c.OpenStay?.Grade,
                c.Condition,
                c.OpenStay?.Inbound.OccurredOn
            )).ToList();
        }

        if (block.VirtualContainerIds.Count == 0) return [];

        var vContainers = await containers.GetByIdsAsync(block.VirtualContainerIds, cancellationToken);
        return vContainers.Select(c => new BlockContainerDto(
            c.Id,
            c.Number.Value,
            c.Size,
            c.OpenStay?.Grade,
            c.Condition,
            c.OpenStay?.Inbound.OccurredOn
        )).ToList();
    }
}

