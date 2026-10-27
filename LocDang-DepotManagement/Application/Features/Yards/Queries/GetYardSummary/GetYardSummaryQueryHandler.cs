using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Queries.GetYardSummary;

public sealed class GetYardSummaryQueryHandler(IYardMetricsQueryService metricsQueryService)
    : IRequestHandler<GetYardSummaryQuery, YardSummaryDto>
{
    public Task<YardSummaryDto> Handle(GetYardSummaryQuery request, CancellationToken cancellationToken)
    {
        return metricsQueryService.GetSummaryAsync(cancellationToken);
    }
}

