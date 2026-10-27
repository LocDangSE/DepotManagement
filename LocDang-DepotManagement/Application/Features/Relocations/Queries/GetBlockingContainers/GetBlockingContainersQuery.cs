using CleanArchitecture.Domain.Constants.Enums;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.DTOs.Rehandle;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Relocations.Queries.GetBlockingContainers;

public sealed record GetBlockingContainersQuery(string ContainerNo) : IRequest<IReadOnlyList<BlockingContainerDto>>;

public sealed class GetBlockingContainersQueryHandler(
    IContainerRepository containers,
    IBlockRepository blocks,
    IMovementRepository movements)
    : IRequestHandler<GetBlockingContainersQuery, IReadOnlyList<BlockingContainerDto>>
{
    public async Task<IReadOnlyList<BlockingContainerDto>> Handle(GetBlockingContainersQuery query, CancellationToken cancellationToken)
    {
        var container = await containers.FindByNumberAsync(query.ContainerNo, cancellationToken);
        var position = container?.OpenStay?.CurrentPosition;
        if (container is null || position is null || position.IsVirtual) return [];

        var block = await blocks.FindByCodeAsync(position.BlockCode, cancellationToken);
        if (block is null) return [];
        var blockingSlots = block.GetBlockingSlots(position, container.Size, container.Id);
        var containerIds = blockingSlots.Where(slot => slot.ContainerId.HasValue).Select(slot => slot.ContainerId!.Value).Distinct().ToList();
        var movementIds = blockingSlots.Where(slot => !slot.ContainerId.HasValue && slot.ReservedForMovementId.HasValue)
            .Select(slot => slot.ReservedForMovementId!.Value).Distinct().ToList();
        foreach (var mvId in movementIds)
        {
            var mv = await movements.GetByIdAsync(mvId, cancellationToken);
            if (mv is not null && !containerIds.Contains(mv.ContainerId))
            {
                containerIds.Add(mv.ContainerId);
            }
        }

        var blockingContainers = await containers.GetByIdsAsync(containerIds.ToArray(), cancellationToken);
        var containerDict = blockingContainers.ToDictionary(c => c.Id);

        var result = new List<BlockingContainerDto>();
        var groupedSlots = blockingSlots.GroupBy(s => s.ContainerId ?? s.ReservedForMovementId!.Value);
        foreach (var group in groupedSlots)
        {
            var slot = group.First();
            if (slot.ContainerId.HasValue && containerDict.TryGetValue(slot.ContainerId.Value, out var c))
            {
                result.Add(new BlockingContainerDto(c.Id, c.Number.Value, slot.Position.ToString(), c.Size));
            }
            else if (slot.ReservedForMovementId.HasValue)
            {
                var mv = await movements.GetByIdAsync(slot.ReservedForMovementId.Value, cancellationToken);
                if (mv is not null && containerDict.TryGetValue(mv.ContainerId, out var mvCont))
                {
                    result.Add(new BlockingContainerDto(mvCont.Id, mvCont.Number.Value, slot.Position.ToString(), mvCont.Size));
                }
                else
                {
                    result.Add(new BlockingContainerDto(Guid.Empty, "ĐÃ ĐẶT TRƯỚC", slot.Position.ToString(), slot.OccupiedSize ?? ContainerSize.Feet20));
                }
            }
        }
        return result;
    }
}
