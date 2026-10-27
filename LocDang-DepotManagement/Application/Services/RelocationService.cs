using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.DTOs.Rehandle;
using LocDang_DepotManagement.Application.Features.Relocations.Commands.CompleteRelocation;
using LocDang_DepotManagement.Application.Features.Relocations.Commands.CreateRelocation;
using LocDang_DepotManagement.Application.Features.Relocations.Queries.GetBlockingContainers;
using LocDang_DepotManagement.Application.Features.Relocations.Queries.GetPendingRelocation;
using LocDang_DepotManagement.Application.Features.Relocations.Queries.GetRehandleContext;
using LocDang_DepotManagement.Application.Features.Relocations.Queries.GetRelocationOptions;
using LocDang_DepotManagement.Application.Features.Relocations.Queries.GetRetrievalPlan;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Services;

/// <summary>
/// Thin Facade service for Relocation domain, coordinating between interface consumers and CQRS handlers via MediatR.
/// </summary>
public sealed class RelocationService(ISender mediator) : IRelocationService
{
    public Task<IReadOnlyList<RelocationOptionDto>> GetOptionsAsync(string containerNo, CancellationToken ct = default) =>
        mediator.Send(new GetRelocationOptionsQuery(containerNo), ct);

    public Task<MovementDto?> GetPendingAsync(string containerNo, CancellationToken ct = default) =>
        mediator.Send(new GetPendingRelocationQuery(containerNo), ct);

    public Task<IReadOnlyList<BlockingContainerDto>> GetBlockingAsync(string containerNo, CancellationToken ct = default) =>
        mediator.Send(new GetBlockingContainersQuery(containerNo), ct);

    public Task<RetrievalPlanDto?> GetPlanAsync(string containerNo, CancellationToken ct = default) =>
        mediator.Send(new GetRetrievalPlanQuery(containerNo), ct);

    public Task<RehandleContextDto?> GetRehandleContextAsync(string? containerNumber, string? orderNumber, Guid? deliveryOrderId, CancellationToken ct = default) =>
        mediator.Send(new GetRehandleContextQuery(containerNumber, orderNumber, deliveryOrderId), ct);

    public Task<MovementDto> CreateAsync(string containerNo, RelocationRequest request, string? ipAddress, CancellationToken ct = default) =>
        mediator.Send(new CreateRelocationCommand(containerNo, request, ipAddress), ct);

    public Task<MovementDto?> CompleteAsync(string containerNo, Guid movementId, string? ipAddress, CancellationToken ct = default) =>
        mediator.Send(new CompleteRelocationCommand(containerNo, movementId, ipAddress), ct);
}
