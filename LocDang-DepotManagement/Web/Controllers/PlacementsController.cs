using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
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
        if (request.Size != ContainerSize.Feet20 && request.Size != ContainerSize.Feet40)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "DOMAIN_INVALID_VALUE",
                Detail = "Kích thước container không hợp lệ. Giá trị hợp lệ: Feet20, Feet40."
            });
        }

        try
        {
            var candidate = await placements.GetCandidateAsync(request.Size, request.BlockCode, ct);
            return candidate is null
                ? Conflict(new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Không có vị trí xếp dỡ",
                    Detail = "Hiện không có slot vật lý hợp lệ cho kích thước container này."
                })
                : Ok(candidate);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "BLOCK_NOT_FOUND",
                Detail = ex.Message
            });
        }
        catch (DomainException ex)
        {
            return UnprocessableEntity(new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = ex.ErrorCode,
                Detail = ex.Message
            });
        }
    }
}
