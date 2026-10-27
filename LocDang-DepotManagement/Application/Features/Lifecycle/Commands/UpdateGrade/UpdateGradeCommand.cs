using System.Text.Json;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Containers;
using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Lifecycle.Commands.UpdateGrade;

public sealed record UpdateGradeCommand(string ContainerNo, GradeUpdateRequest Request, string? IpAddress = null)
    : IRequest<LifecycleSummaryDto?>;

public sealed class UpdateGradeCommandHandler(
    IContainerRepository containers,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : IRequestHandler<UpdateGradeCommand, LifecycleSummaryDto?>
{
    public async Task<LifecycleSummaryDto?> Handle(UpdateGradeCommand command, CancellationToken cancellationToken)
    {
        var containerNo = command.ContainerNo;
        var request = command.Request;
        var ipAddress = command.IpAddress;

        if (await containers.FindByNumberAsync(containerNo, cancellationToken) is null) return null;
        LifecycleSummaryDto? result = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var container = await containers.GetForUpdateByNumberAsync(containerNo, token);
            if (container is null) return;
            var previousGrade = container.OpenStay?.Grade;
            container.Reclassify(request.Grade);
            containers.Update(container);
            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Reclassify, nameof(Container), container.Id.ToString(), "Grade changed", JsonSerializer.Serialize(new { Grade = previousGrade }), JsonSerializer.Serialize(new { request.Grade }), ipAddress, clock.UtcNow),
                token);
            result = ToSummary(container);
        }, cancellationToken);

        return result;
    }

    private static LifecycleSummaryDto ToSummary(Container container) =>
        new(container.Number.Value, container.OpenStay?.Grade ?? ContainerGrade.A, container.Condition, container.OpenStay?.CurrentPosition?.ToString(), container.OpenStay is not null && container.OpenStay.Status != StayStatus.Released, null);
}

