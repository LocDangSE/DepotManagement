using CleanArchitecture.Domain.Authorization;
using LocDang_DepotManagement.Application.DTOs.Audits;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Controllers;

[ApiController]
[Authorize(Roles = AccessRoles.Admin + "," + AccessRoles.Operator)]
[Route("api/audit-logs")]
public sealed class AuditLogsController(IAuditLogService auditLogs) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> Search([FromQuery] AuditLogSearchRequest request, CancellationToken ct)
        => Ok(await auditLogs.SearchAsync(request, ct));
}
