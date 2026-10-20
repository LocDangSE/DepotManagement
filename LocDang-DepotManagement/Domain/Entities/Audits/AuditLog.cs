using CleanArchitecture.Domain.Constants.Enums;

namespace CleanArchitecture.Domain.Entities.Audits;

public sealed class AuditLog
{
    private AuditLog(
        Guid id,
        Guid? userId,
        string username,
        AuditAction action,
        string entityName,
        string? entityId,
        string description,
        string? oldValues,
        string? newValues,
        string? ipAddress,
        DateTimeOffset occurredAt)
    {
        Id = id;
        UserId = userId;
        Username = username;
        Action = action;
        EntityName = entityName;
        EntityId = entityId;
        Description = description;
        OldValues = oldValues;
        NewValues = newValues;
        IpAddress = ipAddress;
        OccurredAt = occurredAt;
    }

    private AuditLog() { Username = null!; EntityName = null!; Description = null!; }

    public Guid Id { get; private set; }
    public Guid? UserId { get; private set; }
    public string Username { get; private set; }
    public AuditAction Action { get; private set; }
    public string EntityName { get; private set; }
    public string? EntityId { get; private set; }
    public string Description { get; private set; }
    public string? OldValues { get; private set; }
    public string? NewValues { get; private set; }
    public string? IpAddress { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }

    public static AuditLog Create(
        Guid? userId,
        string username,
        AuditAction action,
        string entityName,
        string? entityId,
        string description,
        string? oldValues,
        string? newValues,
        string? ipAddress,
        DateTimeOffset occurredAt)
    {
        username = username?.Trim() ?? string.Empty;
        entityName = entityName?.Trim() ?? string.Empty;
        description = description?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(entityName) || string.IsNullOrWhiteSpace(description))
            throw new DomainException(ErrorCodes.InvalidValue, "Thiếu thông tin bắt buộc cho audit log.");

        return new AuditLog(Guid.NewGuid(), userId, username, action, entityName, entityId?.Trim(), description, oldValues, newValues, ipAddress?.Trim(), occurredAt);
    }
}
