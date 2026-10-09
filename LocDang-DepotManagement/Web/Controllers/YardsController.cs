using CleanArchitecture.Domain.Authorization;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/yards")]
public sealed class YardsController(IYardService yards, IPlacementService placement) : ControllerBase
{
    [HttpGet("blocks")]
    public async Task<ActionResult> ListBlocks(CancellationToken ct) => Ok(await yards.ListBlocksAsync(ct));

    [HttpGet("blocks/{blockId:guid}")]
    public async Task<ActionResult> GetBlock(Guid blockId, CancellationToken ct)
        => await yards.GetBlockAsync(blockId, ct) is { } result ? Ok(result) : NotFound();

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPost("blocks")]
    public async Task<ActionResult> CreateBlock([FromBody] BlockSummaryDto request, CancellationToken ct)
    {
        var result = await yards.CreateBlockAsync(request, ct);
        return CreatedAtAction(nameof(GetBlock), new { blockId = result.Id }, result);
    }

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPut("blocks/{blockId:guid}")]
    public async Task<ActionResult> UpdateBlock(Guid blockId, [FromBody] BlockSummaryDto request, CancellationToken ct)
        => await yards.UpdateBlockAsync(blockId, request, ct) is { } result ? Ok(result) : NotFound();

    [Authorize(Roles = AccessRoles.Admin)]
    [HttpDelete("blocks/{blockId:guid}")]
    public async Task<ActionResult> DeleteBlock(Guid blockId, CancellationToken ct)
        => await yards.DeleteBlockAsync(blockId, ct) ? NoContent() : NotFound();

    [HttpGet("locations/availability")]
    public async Task<ActionResult> Availability([FromQuery] LocationAvailabilityRequest request, CancellationToken ct)
    {
        var candidate = await placement.GetCandidateAsync(request.Size, request.BlockCode, ct);
        return candidate is null
            ? Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "No placement available",
                Detail = "No valid physical slot is currently available for this container size."
            })
            : Ok(candidate);
    }

    [HttpGet("blocks/{blockId:guid}/locations")]
    public async Task<ActionResult> Locations(Guid blockId, CancellationToken ct)
        => await yards.GetBlockAsync(blockId, ct) is null
            ? NotFound()
            : Ok(await yards.ListLocationsAsync(blockId, ct));

    [HttpGet("blocks/{blockId:guid}/locations/{bay:int}/{row:int}/{tier:int}")]
    public async Task<ActionResult> Location(Guid blockId, int bay, int row, int tier, CancellationToken ct)
        => await yards.GetLocationAsync(blockId, bay, row, tier, ct) is { } result ? Ok(result) : NotFound();
}
