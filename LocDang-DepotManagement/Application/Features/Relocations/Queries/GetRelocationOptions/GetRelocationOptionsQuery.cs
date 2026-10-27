using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.Features.Relocations.Common;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Relocations.Queries.GetRelocationOptions;

public sealed record GetRelocationOptionsQuery(string ContainerNo) : IRequest<IReadOnlyList<RelocationOptionDto>>;

public sealed class GetRelocationOptionsQueryHandler(
    IContainerRepository containers,
    IBlockRepository blocks)
    : IRequestHandler<GetRelocationOptionsQuery, IReadOnlyList<RelocationOptionDto>>
{
    public async Task<IReadOnlyList<RelocationOptionDto>> Handle(GetRelocationOptionsQuery query, CancellationToken cancellationToken)
    {
        var container = await containers.FindByNumberAsync(query.ContainerNo, cancellationToken);
        if (container is null) return [];
        var allBlocks = await blocks.ListAsync(cancellationToken);
        return RelocationOptionHelper.GetOptionsForContainer(container, allBlocks);
    }
}

