using LocDang_DepotManagement.Application.Interfaces;
using CleanArchitecture.Domain.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/retrieval")]
public sealed class RetrievalController(IRelocationService relocation) : ControllerBase
{
    [HttpGet("{containerNo}/blocking")]
    public async Task<ActionResult> Blocking(string containerNo, CancellationToken ct)
        => Ok(await relocation.GetBlockingAsync(containerNo, ct));

    [HttpGet("{containerNo}/plan")]
    public async Task<ActionResult> Plan(string containerNo, CancellationToken ct)
        => Ok(await relocation.GetPlanAsync(containerNo, ct));

    [HttpGet("context")]
    public async Task<ActionResult> GetContext(
        [FromQuery] string? containerNumber,
        [FromQuery] string? orderNumber,
        [FromQuery] Guid? deliveryOrderId,
        CancellationToken ct)
    {
        var result = await relocation.GetRehandleContextAsync(containerNumber, orderNumber, deliveryOrderId, ct);
        return result is not null ? Ok(result) : NotFound();
    }
}
