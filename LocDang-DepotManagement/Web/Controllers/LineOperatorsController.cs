using CleanArchitecture.Domain.Authorization;
using LocDang_DepotManagement.Application.DTOs.LineOperators;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/line-operators")]
public sealed class LineOperatorsController(ILineOperatorService lineOperators) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LineOperatorDto>>> List([FromQuery] string? search, CancellationToken ct)
        => Ok(await lineOperators.ListAsync(search, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LineOperatorDto>> Get(Guid id, CancellationToken ct)
        => await lineOperators.GetByIdAsync(id, ct) is { } result ? Ok(result) : NotFound();

    [HttpPost]
    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    public async Task<ActionResult<LineOperatorDto>> Create([FromBody] LineOperatorCreateRequest request, CancellationToken ct)
    {
        var result = await lineOperators.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }
}

