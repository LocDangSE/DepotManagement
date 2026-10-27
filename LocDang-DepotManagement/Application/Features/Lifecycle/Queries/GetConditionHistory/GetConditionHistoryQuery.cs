using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using LocDang_DepotManagement.Application.DTOs.Audits;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Lifecycle.Queries.GetConditionHistory;

public sealed record GetConditionHistoryQuery(string ContainerNo) : IRequest<IReadOnlyList<AuditLogDto>>;

public sealed class GetConditionHistoryQueryHandler(
    IContainerRepository containers,
    IAuditLogRepository auditLogs)
    : IRequestHandler<GetConditionHistoryQuery, IReadOnlyList<AuditLogDto>>
{
    public async Task<IReadOnlyList<AuditLogDto>> Handle(GetConditionHistoryQuery query, CancellationToken cancellationToken)
    {
        var container = await containers.FindByNumberAsync(query.ContainerNo, cancellationToken);
        if (container is null) return [];

        var (items, _) = await auditLogs.SearchAsync(
            new AuditLogSearchCriteria(null, null, nameof(Container), container.Id.ToString(), null, null),
            1, 500, cancellationToken);

        return items
            .Where(item => item.Action is AuditAction.ReportDamage or AuditAction.Reclassify)
            .Select(item => new AuditLogDto(
                item.Id, item.UserId, item.Username, item.Action, item.EntityName,
                item.EntityId, item.Description, item.OldValues, item.NewValues,
                item.IpAddress, item.OccurredAt))
            .ToList();
    }
}

