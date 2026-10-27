using LocDang_DepotManagement.Application.DTOs.Audits;
using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.Features.Lifecycle.Commands.GateIn;
using LocDang_DepotManagement.Application.Features.Lifecycle.Commands.GateOut;
using LocDang_DepotManagement.Application.Features.Lifecycle.Commands.MoveContainer;
using LocDang_DepotManagement.Application.Features.Lifecycle.Commands.UpdateCondition;
using LocDang_DepotManagement.Application.Features.Lifecycle.Commands.UpdateGrade;
using LocDang_DepotManagement.Application.Features.Lifecycle.Queries.GetConditionHistory;
using LocDang_DepotManagement.Application.Features.Lifecycle.Queries.GetLifecycle;
using LocDang_DepotManagement.Application.Features.Lifecycle.Queries.GetLifecycleHistory;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Services;

/// <summary>
/// Thin Facade service for Lifecycle domain, coordinating between interface consumers and CQRS handlers via MediatR.
/// </summary>
public sealed class LifecycleService(ISender mediator) : ILifecycleService
{
    public Task<LifecycleSummaryDto?> GetAsync(string containerNo, CancellationToken ct = default) =>
        mediator.Send(new GetLifecycleQuery(containerNo), ct);

    public Task<IReadOnlyList<AuditLogDto>> GetHistoryAsync(string containerNo, CancellationToken ct = default) =>
        mediator.Send(new GetLifecycleHistoryQuery(containerNo), ct);

    public Task<LifecycleSummaryDto> GateInAsync(GateInRequest request, string? ipAddress, CancellationToken ct = default) =>
        mediator.Send(new GateInCommand(request, ipAddress), ct);

    public Task<LifecycleSummaryDto> GateOutAsync(GateOutRequest request, string? ipAddress, CancellationToken ct = default) =>
        mediator.Send(new GateOutCommand(request, ipAddress), ct);

    public Task<LifecycleSummaryDto?> UpdateConditionAsync(string containerNo, ConditionUpdateRequest request, string? ipAddress, CancellationToken ct = default) =>
        mediator.Send(new UpdateConditionCommand(containerNo, request, ipAddress), ct);

    public Task<LifecycleSummaryDto?> UpdateGradeAsync(string containerNo, GradeUpdateRequest request, string? ipAddress, CancellationToken ct = default) =>
        mediator.Send(new UpdateGradeCommand(containerNo, request, ipAddress), ct);

    public Task<LifecycleSummaryDto?> MoveAsync(string containerNo, MoveRequest request, string? ipAddress, CancellationToken ct = default) =>
        mediator.Send(new MoveContainerCommand(containerNo, request, ipAddress), ct);

    public Task<IReadOnlyList<AuditLogDto>> GetConditionHistoryAsync(string containerNo, CancellationToken ct = default) =>
        mediator.Send(new GetConditionHistoryQuery(containerNo), ct);
}
