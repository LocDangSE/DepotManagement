using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/placements")]
public sealed class PlacementsController(IPlacementService placements) : ControllerBase
{
    [HttpGet("candidates")]
    public async Task<ActionResult> Candidates([FromQuery] LocationAvailabilityRequest request, CancellationToken ct)
    {
        var candidate = await placements.GetCandidateAsync(request.Size, request.BlockCode, ct);
        return candidate is null
            ? Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "No placement available",
                Detail = "No valid physical slot is currently available for this container size."
            })
            : Ok(candidate);
    }
}
