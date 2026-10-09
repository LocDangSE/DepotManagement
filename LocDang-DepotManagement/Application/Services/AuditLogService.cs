using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using LocDang_DepotManagement.Application.DTOs.Audits;
using LocDang_DepotManagement.Application.DTOs.Common;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class AuditLogService(IAuditLogRepository repository) : IAuditLogService
{
    public async Task<PagedResult<AuditLogDto>> SearchAsync(AuditLogSearchRequest request, CancellationToken ct = default)
    {
        var (items, total) = await repository.SearchAsync(
            new AuditLogSearchCriteria(request.UserId, request.Action, request.EntityName, null, request.From, request.To),
            request.Page,
            request.PageSize,
            ct);

        return new PagedResult<AuditLogDto>(
            items.Select(Map).ToList(),
            request.Page,
            request.PageSize,
            total);
    }

    private static AuditLogDto Map(AuditLog item) =>
        new(item.Id, item.UserId, item.Username, item.Action, item.EntityName, item.EntityId, item.Description, item.OldValues, item.NewValues, item.IpAddress, item.OccurredAt);
}
