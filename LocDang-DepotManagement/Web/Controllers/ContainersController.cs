using CleanArchitecture.Domain.Authorization;
using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/containers")]
public sealed class ContainersController(IContainerService containers) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> Search([FromQuery] string? status, [FromQuery] string? ownerCode, [FromQuery] string? type, CancellationToken ct)
        => Ok(await containers.SearchAsync(status, ownerCode, type, ct));

    [HttpGet("{containerNo}")]
    public async Task<ActionResult> Get(string containerNo, CancellationToken ct)
        => await containers.GetAsync(containerNo, ct) is { } result ? Ok(result) : NotFound();

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPost]
    public async Task<ActionResult> Create([FromBody] ContainerCreateRequest request, CancellationToken ct)
    {
        var result = await containers.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { containerNo = result.ContainerNumber }, result);
    }

    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    [HttpPut("{containerNo}")]
    public async Task<ActionResult> Update(string containerNo, [FromBody] ContainerUpdateRequest request, CancellationToken ct)
        => await containers.UpdateAsync(containerNo, request, ct) is { } result ? Ok(result) : NotFound();
}
