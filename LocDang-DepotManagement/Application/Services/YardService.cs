using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Features.Yards.Commands.CreateBlock;
using LocDang_DepotManagement.Application.Features.Yards.Commands.DeleteBlock;
using LocDang_DepotManagement.Application.Features.Yards.Commands.PlaceContainer;
using LocDang_DepotManagement.Application.Features.Yards.Commands.UpdateBlock;
using LocDang_DepotManagement.Application.Features.Yards.Queries.GetBlockDetails;
using LocDang_DepotManagement.Application.Features.Yards.Queries.GetLocation;
using LocDang_DepotManagement.Application.Features.Yards.Queries.GetYardSummary;
using LocDang_DepotManagement.Application.Features.Yards.Queries.ListBlockLocations;
using LocDang_DepotManagement.Application.Features.Yards.Queries.ListBlocks;
using LocDang_DepotManagement.Application.Features.Yards.Queries.ListVirtualBlockContainers;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Services;

/// <summary>
/// Thin Facade service for Yard domain, coordinating between interface consumers and CQRS handlers via MediatR.
/// Decoupled from EF Core DbContext to adhere strictly to DIP, SRP, and Clean Architecture.
/// </summary>
public sealed class YardService(ISender mediator) : IYardService
{
    public Task<IReadOnlyList<BlockSummaryDto>> ListBlocksAsync(string? type = null, string? search = null, CancellationToken ct = default) =>
        mediator.Send(new ListBlocksQuery(type, search), ct);

    public Task<BlockDetailsDto?> GetBlockAsync(Guid blockId, CancellationToken ct = default) =>
        mediator.Send(new GetBlockDetailsQuery(blockId), ct);

    public Task<BlockSummaryDto> CreateBlockAsync(BlockSummaryDto request, CancellationToken ct = default) =>
        mediator.Send(new CreateBlockCommand(request), ct);

    public Task<BlockSummaryDto?> UpdateBlockAsync(Guid blockId, BlockSummaryDto request, CancellationToken ct = default) =>
        mediator.Send(new UpdateBlockCommand(blockId, request), ct);

    public Task<bool> DeleteBlockAsync(Guid blockId, CancellationToken ct = default) =>
        mediator.Send(new DeleteBlockCommand(blockId), ct);

    public Task<IReadOnlyList<YardSlotDto>> ListLocationsAsync(Guid blockId, CancellationToken ct = default) =>
        mediator.Send(new ListBlockLocationsQuery(blockId), ct);

    public Task<YardSlotDto?> GetLocationAsync(Guid blockId, int bay, int row, int tier, CancellationToken ct = default) =>
        mediator.Send(new GetLocationQuery(blockId, bay, row, tier), ct);

    public Task<IReadOnlyList<BlockContainerDto>> ListVirtualBlockContainersAsync(Guid blockId, CancellationToken ct = default) =>
        mediator.Send(new ListVirtualBlockContainersQuery(blockId), ct);

    public Task<YardSummaryDto> GetSummaryAsync(CancellationToken ct = default) =>
        mediator.Send(new GetYardSummaryQuery(), ct);

    public Task<YardSlotDto> PlaceContainerAsync(YardPlacementRequest request, string? ipAddress = null, CancellationToken ct = default) =>
        mediator.Send(new PlaceContainerCommand(request, ipAddress), ct);
}
