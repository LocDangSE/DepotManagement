using CleanArchitecture.Domain.Authorization;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Controllers;

[ApiController]
[Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
[Route("api/dashboard")]
public sealed class DashboardController(IYardService yards) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<ActionResult> Summary(CancellationToken ct)
    {
        var summary = await yards.GetSummaryAsync(ct);
        return Ok(new
        {
            totalContainersInYard = summary.Containers.Total,
            totalOccupiedSlots = summary.Slots.OccupiedSlots,
            totalYardSlots = summary.Slots.TotalSlots,
            yardOccupancyRatePercent = summary.Slots.OccupancyRate,
            gateInTodayCount = summary.GateActivity?.GateInToday ?? 0,
            gateOutTodayCount = summary.GateActivity?.GateOutToday ?? 0,
            activeDeliveryOrdersCount = summary.DeliveryOrders.ActiveCount,
            pendingRelocationsCount = 0
        });
    }
}

