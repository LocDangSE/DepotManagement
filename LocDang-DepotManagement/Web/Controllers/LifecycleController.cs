using CleanArchitecture.Domain.Authorization;
using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/lifecycle")]
public sealed class LifecycleController(ILifecycleService lifecycle, IRelocationService relocation) : ControllerBase
{
    [HttpGet("{containerNo}")]
    public async Task<ActionResult> Get(string containerNo, CancellationToken ct)
        => await lifecycle.GetAsync(containerNo, ct) is { } result ? Ok(result) : NotFound();

    [HttpGet("{containerNo}/history")]
    public async Task<ActionResult> History(string containerNo, CancellationToken ct) => Ok(await lifecycle.GetHistoryAsync(containerNo, ct));

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPost("gate-in")]
    public async Task<ActionResult> GateIn([FromBody] GateInRequest request, CancellationToken ct)
    {
        var result = await lifecycle.GateInAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return CreatedAtAction(nameof(Get), new { containerNo = result.ContainerNumber }, result);
    }

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPost("gate-out")]
    public async Task<ActionResult> GateOut([FromBody] GateOutRequest request, CancellationToken ct)
        => Ok(await lifecycle.GateOutAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPut("{containerNo}/move")]
    public async Task<ActionResult> Move(string containerNo, [FromBody] MoveRequest request, CancellationToken ct)
        => await lifecycle.MoveAsync(containerNo, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct) is { } result ? Ok(result) : NotFound();

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpGet("{containerNo}/relocation-options")]
    public async Task<ActionResult> RelocationOptions(string containerNo, CancellationToken ct)
        => Ok(await relocation.GetOptionsAsync(containerNo, ct));

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpGet("{containerNo}/relocation/pending")]
    public async Task<ActionResult> GetPendingRelocation(string containerNo, CancellationToken ct)
    {
        var movement = await relocation.GetPendingAsync(containerNo, ct);
        return movement is null ? NoContent() : Ok(movement);
    }

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPost("{containerNo}/relocation")]
    public async Task<ActionResult> CreateRelocation(string containerNo, [FromBody] LocDang_DepotManagement.Application.DTOs.Movements.RelocationRequest request, CancellationToken ct)
        => Ok(await relocation.CreateAsync(containerNo, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPut("{containerNo}/relocation/{movementId:guid}/complete")]
    public async Task<ActionResult> CompleteRelocation(string containerNo, Guid movementId, CancellationToken ct)
        => Ok(await relocation.CompleteAsync(containerNo, movementId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPut("{containerNo}/condition")]
    public async Task<ActionResult> Condition(string containerNo, [FromBody] ConditionUpdateRequest request, CancellationToken ct)
        => await lifecycle.UpdateConditionAsync(containerNo, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct) is { } result ? Ok(result) : NotFound();

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpGet("{containerNo}/condition-history")]
    public async Task<ActionResult> ConditionHistory(string containerNo, CancellationToken ct)
        => Ok(await lifecycle.GetConditionHistoryAsync(containerNo, ct));

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPut("{containerNo}/grade")]
    public async Task<ActionResult> Grade(string containerNo, [FromBody] GradeUpdateRequest request, CancellationToken ct)
        => await lifecycle.UpdateGradeAsync(containerNo, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct) is { } result ? Ok(result) : NotFound();
}
