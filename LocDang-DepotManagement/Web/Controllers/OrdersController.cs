using CleanArchitecture.Domain.Authorization;
using LocDang_DepotManagement.Application.DTOs.Orders;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/orders")]
public sealed class OrdersController(IDeliveryOrderService orders) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    public async Task<ActionResult> Create([FromBody] DeliveryOrderCreateRequest request, CancellationToken ct)
    {
        var result = await orders.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { orderId = result.Id }, result);
    }

    [HttpGet]
    public async Task<ActionResult> Search([FromQuery] Guid? lineOperatorId, [FromQuery] string? customerTaxCode, [FromQuery] string? status, CancellationToken ct)
        => Ok(await orders.SearchAsync(lineOperatorId, customerTaxCode, status, ct));

    [HttpGet("{orderId:guid}")]
    public async Task<ActionResult> Get(Guid orderId, CancellationToken ct)
        => await orders.GetAsync(orderId, ct) is { } result ? Ok(result) : NotFound();

    [HttpGet("{orderId:guid}/status")]
    public async Task<ActionResult> Status(Guid orderId, CancellationToken ct)
        => await orders.GetStatusAsync(orderId, ct) is { } result ? Ok(result) : NotFound();

    [HttpPut("{orderId:guid}")]
    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    public async Task<ActionResult> Update(Guid orderId, [FromBody] DeliveryOrderUpdateRequest request, CancellationToken ct)
        => await orders.UpdateAsync(orderId, request, ct) is { } result ? Ok(result) : NotFound();

    [HttpPut("{orderId:guid}/cancel")]
    [Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
    public async Task<ActionResult> Cancel(Guid orderId, CancellationToken ct)
        => await orders.CancelAsync(orderId, ct) is { } result ? Ok(result) : NotFound();
}
