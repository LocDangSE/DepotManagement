using LocDang_DepotManagement.Application.DTOs.Yards;

namespace LocDang_DepotManagement.Application.Interfaces;

/// <summary>
/// Abstraction for querying read-only aggregated metrics for yard and dashboard.
/// Follows Clean Architecture by decoupling Application from persistence details.
/// </summary>
public interface IYardMetricsQueryService
{
    Task<YardSummaryDto> GetSummaryAsync(CancellationToken ct = default);
}

