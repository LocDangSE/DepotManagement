using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/rehandle")]
public sealed class RehandleController(IRelocationService relocation) : ControllerBase
{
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

