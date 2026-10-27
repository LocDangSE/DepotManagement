using CleanArchitecture.Domain.Constants.Enums;
using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Lifecycle.Queries.GetLifecycle;

public sealed record GetLifecycleQuery(string ContainerNo) : IRequest<LifecycleSummaryDto?>;

public sealed class GetLifecycleQueryHandler(IContainerRepository containers)
    : IRequestHandler<GetLifecycleQuery, LifecycleSummaryDto?>
{
    public async Task<LifecycleSummaryDto?> Handle(GetLifecycleQuery query, CancellationToken cancellationToken)
    {
        var container = await containers.FindByNumberAsync(query.ContainerNo, cancellationToken);
        if (container is null) return null;

        return new LifecycleSummaryDto(
            container.Number.Value,
            container.OpenStay?.Grade ?? ContainerGrade.A,
            container.Condition,
            container.OpenStay?.CurrentPosition?.ToString(),
            container.OpenStay is not null && container.OpenStay.Status != StayStatus.Released,
            null);
    }
}

