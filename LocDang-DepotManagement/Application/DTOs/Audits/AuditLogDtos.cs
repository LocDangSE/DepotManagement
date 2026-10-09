using CleanArchitecture.Domain.Constants.Enums;

namespace LocDang_DepotManagement.Application.DTOs.Audits;

public sealed record AuditLogDto(
    Guid Id,
    Guid? UserId,
    string Username,
    AuditAction Action,
    string EntityName,
    string? EntityId,
    string Description,
    string? OldValues,
    string? NewValues,
    string? IpAddress,
    DateTimeOffset OccurredAt);

public sealed record AuditLogSearchRequest(
    Guid? UserId,
    AuditAction? Action,
    string? EntityName,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int Page,
    int PageSize);
