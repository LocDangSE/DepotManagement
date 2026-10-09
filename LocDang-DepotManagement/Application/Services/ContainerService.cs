using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Common;
using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class ContainerService(
    IContainerRepository containers,
    ILineOperatorRepository lineOperators,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : IContainerService
{
    public async Task<PagedResult<ContainerSummaryDto>> SearchAsync(string? status, string? ownerCode, string? type, CancellationToken ct = default)
    {
        var items = await containers.ListAsync(ct);
        if (!string.IsNullOrWhiteSpace(ownerCode))
            items = items.Where(item => item.OwnerId.ToString().Contains(ownerCode.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(type))
            items = items.Where(item => item.Type.ToString().Contains(type.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(status))
            items = items.Where(item => item.Condition.ToString().Contains(status.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        return new PagedResult<ContainerSummaryDto>(items.Select(ToSummary).ToList(), 1, items.Count, items.Count);
    }

    public async Task<ContainerDetailsDto?> GetAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        return container is null ? null : ToDetails(container);
    }

    public async Task<ContainerDetailsDto> CreateAsync(ContainerCreateRequest request, CancellationToken ct = default)
    {
        var ownerExists = await lineOperators.GetByIdAsync(request.OwnerId, ct);
        if (ownerExists is null) throw new DomainException(ErrorCodes.InvalidValue, "Owner does not exist.");
        var number = ContainerNumber.Parse(request.ContainerNumber);
        if (await containers.ExistsByNumberAsync(number.Value, ct))
            throw new DomainException(ErrorCodes.InvalidValue, "Container number already exists.");

        var container = Container.Create(
            number,
            request.Type,
            IsoCode.Create(request.IsoCode),
            request.Size,
            Weight.Create(request.MaxWeightKg),
            Weight.Create(request.TareWeightKg),
            request.DateOfManufacture,
            request.OwnerId);

        await containers.AddAsync(container, ct);
        await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Create, nameof(Container), container.Id.ToString(), "Container created", null, JsonSerializer.Serialize(new { container.Number.Value }), null, clock.UtcNow), ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ToDetails(container);
    }

    public async Task<ContainerDetailsDto?> UpdateAsync(string containerNo, ContainerUpdateRequest request, CancellationToken ct = default)
    {
        if (await containers.FindByNumberAsync(containerNo, ct) is null) return null;
        if (await lineOperators.GetByIdAsync(request.OwnerId, ct) is null)
            throw new DomainException(ErrorCodes.InvalidValue, "Owner does not exist.");
        ContainerDetailsDto? result = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var container = await containers.GetForUpdateByNumberAsync(containerNo, token);
            if (container is null) return;

            var oldValues = JsonSerializer.Serialize(new { container.Type, IsoCode = container.IsoCode.Value, container.Size, container.OwnerId });
            container.UpdateDetails(
                request.Type,
                IsoCode.Create(request.IsoCode),
                request.Size,
                Weight.Create(request.MaxWeightKg),
                Weight.Create(request.TareWeightKg),
                request.DateOfManufacture,
                request.OwnerId);
            containers.Update(container);
            var newValues = JsonSerializer.Serialize(new { container.Type, IsoCode = container.IsoCode.Value, container.Size, container.OwnerId });
            await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Update, nameof(Container), container.Id.ToString(), "Container details updated", oldValues, newValues, null, clock.UtcNow), token);
            result = ToDetails(container);
        }, ct);
        return result;
    }

    private static ContainerSummaryDto ToSummary(Container container) =>
        new(container.Id, container.Number.Value, container.Type, container.IsoCode.Value, container.Size, container.MaxWeight.Kilograms, container.TareWeight.Kilograms, container.OwnerId.ToString(), container.Condition, container.OpenStay?.CurrentPosition?.ToString());

    private static ContainerDetailsDto ToDetails(Container container) =>
        new(container.Id, container.Number.Value, container.Type, container.IsoCode.Value, container.Size, container.MaxWeight.Kilograms, container.TareWeight.Kilograms, container.DateOfManufacture, container.OwnerId, container.Condition,
            container.OpenStay is null ? null : new LifecycleSummaryDto(container.Number.Value, container.OpenStay.Grade, container.OpenStay.Condition, container.OpenStay.CurrentPosition?.ToString(), container.OpenStay.Status == StayStatus.InYard || container.OpenStay.Status == StayStatus.GatedIn, null));
}
