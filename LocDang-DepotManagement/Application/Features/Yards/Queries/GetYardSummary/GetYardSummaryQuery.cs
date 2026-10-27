using LocDang_DepotManagement.Application.DTOs.Yards;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Yards.Queries.GetYardSummary;

public sealed record GetYardSummaryQuery : IRequest<YardSummaryDto>;

