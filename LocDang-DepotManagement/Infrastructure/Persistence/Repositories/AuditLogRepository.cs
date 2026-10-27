using CleanArchitecture.Domain.Entities.Audits;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Repositories;

public sealed class AuditLogRepository(AppDbContext db)
    : Repository<AuditLog>(db), IAuditLogRepository
{
    public async Task<(IReadOnlyList<AuditLog> Items, int TotalCount)> SearchAsync(
        AuditLogSearchCriteria criteria,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1) throw new ArgumentOutOfRangeException();

        var query = Db.AuditLogs.AsNoTracking().AsQueryable();
        if (criteria.UserId is not null) query = query.Where(log => log.UserId == criteria.UserId);
        if (criteria.Action is not null) query = query.Where(log => log.Action == criteria.Action);
        if (!string.IsNullOrWhiteSpace(criteria.EntityName)) query = query.Where(log => log.EntityName == criteria.EntityName.Trim());
        if (!string.IsNullOrWhiteSpace(criteria.EntityId)) query = query.Where(log => log.EntityId == criteria.EntityId.Trim());
        if (criteria.From is not null) query = query.Where(log => log.OccurredAt >= criteria.From);
        if (criteria.To is not null) query = query.Where(log => log.OccurredAt <= criteria.To);

        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByDescending(log => log.OccurredAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return (items, totalCount);
    }

    public override void Update(AuditLog entity) =>
        throw new NotSupportedException("Nhật ký kiểm toán (AuditLog) là dữ liệu bất biến (append-only), không được phép sửa đổi.");

    public override void Remove(AuditLog entity) =>
        throw new NotSupportedException("Nhật ký kiểm toán (AuditLog) là dữ liệu bất biến (append-only), không được phép xóa.");
}
