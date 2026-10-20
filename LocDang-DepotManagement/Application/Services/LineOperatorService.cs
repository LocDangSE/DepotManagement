using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.LineOperators;
using LocDang_DepotManagement.Application.DTOs.LineOperators;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class LineOperatorService(
    ILineOperatorRepository lineOperators,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ILineOperatorService
{
    public async Task<IReadOnlyList<LineOperatorDto>> ListAsync(string? search = null, CancellationToken ct = default)
    {
        var items = await lineOperators.ListActiveAsync(ct);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            items = items.Where(o =>
                o.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                o.Code.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return items
            .OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase)
            .Select(o => new LineOperatorDto(o.Id, o.Code, o.Name, o.IsActive))
            .ToList();
    }

    public async Task<LineOperatorDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await lineOperators.GetByIdAsync(id, ct);
        return entity is null ? null : new LineOperatorDto(entity.Id, entity.Code, entity.Name, entity.IsActive);
    }

    public async Task<LineOperatorDto> CreateAsync(LineOperatorCreateRequest request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
            throw new DomainException(ErrorCodes.InvalidValue, "Mã và tên hãng khai thác là bắt buộc.");

        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();

        if (code.Length is < 2 or > 10)
            throw new DomainException(ErrorCodes.InvalidValue, "Mã hãng khai thác phải từ 2 đến 10 ký tự.");

        if (name.Length is 0 or > 200)
            throw new DomainException(ErrorCodes.InvalidValue, "Tên hãng khai thác không được vượt quá 200 ký tự.");

        var existing = await lineOperators.FindByCodeAsync(code, ct);
        if (existing is not null)
            throw new DomainException("LINE_OPERATOR_CODE_ALREADY_EXISTS", "Mã hãng khai thác đã tồn tại.");

        var entity = LineOperator.Create(code, name);
        await lineOperators.AddAsync(entity, ct);
        await auditLogs.AddAsync(AuditLog.Create(
            currentUser.UserId,
            currentUser.Username ?? "[system]",
            AuditAction.Create,
            nameof(LineOperator),
            entity.Id.ToString(),
            "Line operator created",
            null,
            JsonSerializer.Serialize(new { entity.Code, entity.Name }),
            null,
            clock.UtcNow), ct);

        await unitOfWork.SaveChangesAsync(ct);
        return new LineOperatorDto(entity.Id, entity.Code, entity.Name, entity.IsActive);
    }
}
