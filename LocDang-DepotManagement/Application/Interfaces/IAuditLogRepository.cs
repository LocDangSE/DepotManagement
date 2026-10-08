using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Constants.Enums;

namespace LocDang_DepotManagement.Application.Interfaces;

public sealed record AuditLogSearchCriteria(
    Guid? UserId,
    AuditAction? Action,
    string? EntityName,
    string? EntityId,
    DateTimeOffset? From,
    DateTimeOffset? To);

public interface IAuditLogRepository : IRepository<AuditLog>
{
    Task<(IReadOnlyList<AuditLog> Items, int TotalCount)> SearchAsync(
        AuditLogSearchCriteria criteria,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
