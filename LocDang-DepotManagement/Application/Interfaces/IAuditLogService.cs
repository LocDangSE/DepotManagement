using CleanArchitecture.Domain.Constants.Enums;
using LocDang_DepotManagement.Application.DTOs.Audits;
using LocDang_DepotManagement.Application.DTOs.Common;

namespace LocDang_DepotManagement.Application.Interfaces;

public interface IAuditLogService
{
    Task<PagedResult<AuditLogDto>> SearchAsync(AuditLogSearchRequest request, CancellationToken ct = default);
}
