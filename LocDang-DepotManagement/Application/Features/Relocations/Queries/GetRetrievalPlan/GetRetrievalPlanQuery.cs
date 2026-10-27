using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.DTOs.Rehandle;
using LocDang_DepotManagement.Application.Features.Relocations.Common;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Relocations.Queries.GetRetrievalPlan;

public sealed record GetRetrievalPlanQuery(string ContainerNo) : IRequest<RetrievalPlanDto?>;

public sealed class GetRetrievalPlanQueryHandler(
    IContainerRepository containers,
    IBlockRepository blocks,
    IMovementRepository movements)
    : IRequestHandler<GetRetrievalPlanQuery, RetrievalPlanDto?>
{
    public async Task<RetrievalPlanDto?> Handle(GetRetrievalPlanQuery query, CancellationToken cancellationToken)
    {
        var container = await containers.FindByNumberAsync(query.ContainerNo, cancellationToken);
        if (container is null) return null;

        var blockers = await GetBlockingAsync(query.ContainerNo, cancellationToken);
        var steps = new List<RelocationPlanStepDto>(blockers.Count);
        var allYardBlocks = (await blocks.ListAsync(cancellationToken)).ToList();
        var blockerContainers = await containers.GetByIdsAsync(blockers.Select(b => b.ContainerId).ToArray(), cancellationToken);
        var blockerDict = blockerContainers.ToDictionary(c => c.Id);

        foreach (var blocker in blockers)
        {
            blockerDict.TryGetValue(blocker.ContainerId, out var blockerCont);
            var options = blockerCont is not null
                ? RelocationOptionHelper.GetOptionsForContainer(blockerCont, allYardBlocks)
                : RelocationOptionHelper.GetOptionsForContainer(
                    (await containers.FindByNumberAsync(blocker.ContainerNumber, cancellationToken))!,
                    allYardBlocks);

            var preferred = options.FirstOrDefault(o => o.IsPreferred) ?? options.FirstOrDefault();
            if (preferred is not null && blockerCont is not null)
            {
                var assignedBlock = allYardBlocks.FirstOrDefault(b => b.Code.Equals(preferred.BlockCode, StringComparison.OrdinalIgnoreCase));
                if (assignedBlock is not null)
                {
                    var assignedPos = YardPosition.Create(assignedBlock.Code, preferred.Bay, preferred.Row, preferred.Tier);
                    try
                    {
                        assignedBlock.Occupy(blocker.ContainerId, blockerCont.Size, assignedPos);
                    }
                    catch
                    {
                        // Ignore constraint violations during simulation
                    }
                }
            }

            steps.Add(new RelocationPlanStepDto(blocker.ContainerId, blocker.ContainerNumber, blocker.Position, options));
        }

        return new RetrievalPlanDto(
            container.Number.Value,
            container.OpenStay?.CurrentPosition?.ToString(),
            blockers,
            steps);
    }

    private async Task<IReadOnlyList<BlockingContainerDto>> GetBlockingAsync(string containerNo, CancellationToken ct)
    {
        var handler = new GetBlockingContainers.GetBlockingContainersQueryHandler(containers, blocks, movements);
        return await handler.Handle(new GetBlockingContainers.GetBlockingContainersQuery(containerNo), ct);
    }
}
