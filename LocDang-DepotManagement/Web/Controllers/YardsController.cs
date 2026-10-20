using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Authorization;
using CleanArchitecture.Domain.Constants.Enums;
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
    public async Task<ActionResult> ListBlocks([FromQuery] string? type, [FromQuery] string? search, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(type))
        {
            var isValidType = string.Equals(type, "Virtual", StringComparison.OrdinalIgnoreCase) ||
                              Enum.TryParse<BlockType>(type, true, out _);
            if (!isValidType)
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "DOMAIN_INVALID_VALUE",
                    Detail = "Bộ lọc loại block không hợp lệ. Giá trị hợp lệ: Only20, Only40, Mixed, Virtual."
                });
            }
        }

        return Ok(await yards.ListBlocksAsync(type, search, ct));
    }

    [HttpGet("summary")]
    public async Task<ActionResult> Summary(CancellationToken ct) =>
        Ok(await yards.GetSummaryAsync(ct));

    [HttpGet("blocks/{blockId:guid}")]
    public async Task<ActionResult> GetBlock(Guid blockId, CancellationToken ct)
        => await yards.GetBlockAsync(blockId, ct) is { } result ? Ok(result) : NotFound();

    [HttpGet("blocks/{blockId:guid}/containers")]
    public async Task<ActionResult> BlockContainers(Guid blockId, CancellationToken ct)
    {
        var block = await yards.GetBlockAsync(blockId, ct);
        if (block is null) return NotFound();
        return Ok(await yards.ListVirtualBlockContainersAsync(blockId, ct));
    }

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
            var candidate = await placement.GetCandidateAsync(request.Size, request.BlockCode, ct);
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

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPost("locations/placements")]
    public async Task<ActionResult> PlaceContainer([FromBody] YardPlacementRequest request, CancellationToken ct)
    {
        var result = await yards.PlaceContainerAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Ok(result);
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
