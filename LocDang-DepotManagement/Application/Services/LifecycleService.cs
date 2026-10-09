using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Audits;
using LocDang_DepotManagement.Application.DTOs.Containers;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class LifecycleService(
    IContainerRepository containers,
    IBlockRepository blocks,
    IDeliveryOrderRepository orders,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ILifecycleService
{
    public async Task<LifecycleSummaryDto?> GetAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        return container is null ? null : ToSummary(container);
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetHistoryAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        if (container is null) return [];
        var (items, _) = await auditLogs.SearchAsync(new AuditLogSearchCriteria(null, null, nameof(Container), container.Id.ToString(), null, null), 1, 500, ct);
        return items.Select(ToAuditDto).ToList();
    }

    public async Task<LifecycleSummaryDto> GateInAsync(GateInRequest request, string? ipAddress, CancellationToken ct = default)
    {
        var initialContainer = await containers.FindByNumberAsync(request.ContainerNumber, ct)
            ?? throw new DomainException(ErrorCodes.InvalidValue, "Container not found.");

        if (initialContainer.OpenStay is not null && initialContainer.OpenStay.Status != StayStatus.Released)
            throw new DomainException(ErrorCodes.BusinessRule12, "Container already has an open stay.");

        var suppliedCoordinates = new[] { request.Bay, request.Row, request.Tier }.Count(value => value.HasValue);
        if (suppliedCoordinates is not 0 and not 3)
            throw new DomainException(ErrorCodes.InvalidValue, "Bay, row, and tier must be supplied together.");
        if (suppliedCoordinates == 3 && request.BlockId is null)
            throw new DomainException(ErrorCodes.InvalidValue, "BlockId is required when an explicit yard position is supplied.");

        var candidates = request.BlockId is null
            ? await blocks.ListAsync(ct)
            : [await blocks.GetByIdAsync(request.BlockId.Value, ct) ?? throw new DomainException(ErrorCodes.InvalidValue, "Placement block not found.")];
        var eligibleBlocks = candidates
            .Where(block => !block.IsVirtual && block.CanAccept(initialContainer.Size))
            .OrderBy(block => block.Type == BlockType.Mixed)
            .ThenBy(block => block.Code)
            .ToArray();
        var inbound = TransportInfo.Create(request.Inbound.Kind, request.Inbound.Reference, request.Inbound.OccurredOn);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var allocationConflict = false;
            foreach (var candidate in eligibleBlocks)
            {
                var placedContainer = false;
                try
                {
                    await unitOfWork.ExecuteInTransactionAsync(async token =>
                    {
                        var container = await containers.GetForUpdateByNumberAsync(request.ContainerNumber, token)
                            ?? throw new DomainException(ErrorCodes.InvalidValue, "Container not found.");
                        if (container.OpenStay is { Status: not StayStatus.Released })
                            throw new DomainException(ErrorCodes.BusinessRule12, "Container already has an open stay.");

                        var block = await blocks.GetForUpdateAsync(candidate.Id, token);
                        if (block is null || block.IsVirtual || !block.CanAccept(container.Size))
                            return;

                        var position = suppliedCoordinates == 3
                            ? YardPosition.Create(block.Code, request.Bay!.Value, request.Row!.Value, request.Tier!.Value)
                            : block.FindAvailablePosition(container.Size);
                        if (position is null) return;

                        var matchingSlots = block.Slots
    .Where(slot =>
        slot.Position.Row == position.Row &&
        slot.Position.Tier == position.Tier)
    .ToList();

                        Console.WriteLine(
                            $"Position = Bay {position.Bay}, Row {position.Row}, Tier {position.Tier}");

                        foreach (var slot in matchingSlots)
                        {
                            Console.WriteLine(
                                $"Candidate slot: Bay {slot.Position.Bay}, " +
                                $"Row {slot.Position.Row}, " +
                                $"Tier {slot.Position.Tier}");
                        }


                        block.Occupy(container.Id, container.Size, position);
                        var slotIds = GetSlotIds(block, container.Size, position);
                        if (await containers.AssignSlotsAsync(slotIds, container.Id, container.Size, token) != slotIds.Count)
                        {
                            allocationConflict = true;
                            return;
                        }

                        var now = clock.UtcNow;
                        container.GateIn(
                            request.LineOperatorId,
                            request.Grade,
                            request.Condition,
                            inbound);
                        container.PlaceAt(position);
                        await auditLogs.AddAsync(
                            AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]",
                                AuditAction.GateIn, nameof(Container), container.Id.ToString(), "Gate in",
                                null, null, ipAddress, now),
                            token);
                        placedContainer = true;
                    }, ct);
                }
                catch (DomainException ex) when (ex.ErrorCode == ErrorCodes.BusinessRule10)
                {
                    allocationConflict = true;
                }

                if (placedContainer)
                {
                    var result = await containers.FindByNumberAsync(request.ContainerNumber, ct);
                    return ToSummary(result
                        ?? throw new DomainException(ErrorCodes.InvalidValue, "Container not found after Gate-In."));
                }
            }

            if (!allocationConflict) break;
        }

        throw new DomainException(
            ErrorCodes.BusinessRule10,
            "No valid placement slot is available after rechecking the block. Choose another block or try again.");
    }

    public async Task<LifecycleSummaryDto> GateOutAsync(GateOutRequest request, string? ipAddress, CancellationToken ct = default)
    {
        var initialContainer = await containers.FindByNumberAsync(request.ContainerNumber, ct)
            ?? throw new DomainException(ErrorCodes.InvalidValue, "Container not found.");
        var initialStay = initialContainer.OpenStay ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container has no active stay.");
        var initialOrder = await orders.GetByIdAsync(request.DeliveryOrderId, ct)
            ?? throw new DomainException(ErrorCodes.BusinessRule07, "Delivery order not found.");
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (!initialOrder.CanRelease(initialContainer, today))
            throw new DomainException(ErrorCodes.BusinessRule07, "Delivery order cannot release this container.");

        var outbound = TransportInfo.Create(request.Outbound.Kind, request.Outbound.Reference, request.Outbound.OccurredOn);
        LifecycleSummaryDto? result = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var container = await containers.GetForUpdateByNumberAsync(request.ContainerNumber, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Container not found.");
            var stay = container.OpenStay;
            if (stay is null || stay.Status == StayStatus.Released)
                throw new DomainException(ErrorCodes.BusinessRule12, "Container has no active stay.");
            var order = await orders.GetByIdAsync(request.DeliveryOrderId, token)
                ?? throw new DomainException(ErrorCodes.BusinessRule07, "Delivery order not found.");
            if (!order.CanRelease(container, today))
                throw new DomainException(ErrorCodes.BusinessRule07, "Delivery order cannot release this container.");

            if (stay.CurrentPosition is { } currentPosition)
            {
                var blockSnapshot = await blocks.FindByCodeAsync(currentPosition.BlockCode, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container's current block was not found.");
                var block = await blocks.GetForUpdateAsync(blockSnapshot.Id, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container's current block was not found.");
                if (!currentPosition.IsVirtual &&
                    IsBlockedByHigherContainer(block, currentPosition, container.Size, container.Id))
                    throw new DomainException(ErrorCodes.BusinessRule13, "Blocking containers must be relocated before gate-out.");

                block.Vacate(container.Id);
                blocks.Update(block);
            }

            if (!await orders.RegisterReleaseAtomicallyAsync(order.Id, container.Type, container.Size, today, token))
                throw new DomainException(ErrorCodes.BusinessRule07, "Delivery order quantity is exhausted or no longer releasable.");

            container.Release(request.DeliveryOrderId, outbound);
            containers.Update(container);
            await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.GateOut, nameof(Container), container.Id.ToString(), "Gate out", null, null, ipAddress, clock.UtcNow), token);
            result = ToSummary(container);
        }, ct);
        return result!;
    }

    public async Task<LifecycleSummaryDto?> UpdateConditionAsync(string containerNo, ConditionUpdateRequest request, string? ipAddress, CancellationToken ct = default)
    {
        if (await containers.FindByNumberAsync(containerNo, ct) is null) return null;
        LifecycleSummaryDto? result = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var container = await containers.GetForUpdateByNumberAsync(containerNo, token);
            if (container is null) return;
            var previousCondition = container.Condition;
            container.ReportDamage(request.Condition);
            containers.Update(container);
            await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.ReportDamage, nameof(Container), container.Id.ToString(), "Condition changed", JsonSerializer.Serialize(new { Condition = previousCondition }), JsonSerializer.Serialize(new { request.Condition }), ipAddress, clock.UtcNow), token);
            result = ToSummary(container);
        }, ct);
        return result;
    }

    public async Task<LifecycleSummaryDto?> UpdateGradeAsync(string containerNo, GradeUpdateRequest request, string? ipAddress, CancellationToken ct = default)
    {
        if (await containers.FindByNumberAsync(containerNo, ct) is null) return null;
        LifecycleSummaryDto? result = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var container = await containers.GetForUpdateByNumberAsync(containerNo, token);
            if (container is null) return;
            var previousGrade = container.OpenStay?.Grade;
            container.Reclassify(request.Grade);
            containers.Update(container);
            await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Reclassify, nameof(Container), container.Id.ToString(), "Grade changed", JsonSerializer.Serialize(new { Grade = previousGrade }), JsonSerializer.Serialize(new { request.Grade }), ipAddress, clock.UtcNow), token);
            result = ToSummary(container);
        }, ct);
        return result;
    }

    public async Task<LifecycleSummaryDto?> MoveAsync(string containerNo, MoveRequest request, string? ipAddress, CancellationToken ct = default)
    {
        if (await containers.FindByNumberAsync(containerNo, ct) is null) return null;
        var targetSnapshot = await blocks.FindByCodeAsync(request.BlockCode, ct)
            ?? throw new DomainException(ErrorCodes.InvalidValue, "Target block not found.");
        LifecycleSummaryDto? result = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var container = await containers.GetForUpdateByNumberAsync(containerNo, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Container not found.");
            var stay = container.OpenStay ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container has no active stay.");
            var sourcePosition = stay.CurrentPosition
                ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container has no current position.");
            var sourceSnapshot = await blocks.FindByCodeAsync(sourcePosition.BlockCode, token)
                ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container's current block was not found.");

            var lockedBlocks = new Dictionary<Guid, Block>();
            foreach (var blockId in new[] { sourceSnapshot.Id, targetSnapshot.Id }.Distinct().Order())
                lockedBlocks.Add(blockId, await blocks.GetForUpdateAsync(blockId, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule12, "A placement block was not found."));

            var sourceBlock = lockedBlocks[sourceSnapshot.Id];
            var targetBlock = lockedBlocks[targetSnapshot.Id];
            var targetPosition = YardPosition.Create(targetBlock.Code, request.Bay, request.Row, request.Tier);
            blocks.Update(sourceBlock);
            sourceBlock.Vacate(container.Id);
            targetBlock.Occupy(container.Id, container.Size, targetPosition);
            blocks.Update(targetBlock);
            container.Relocate(targetPosition);
            containers.Update(container);
            await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Move, nameof(Container), container.Id.ToString(), "Container moved", JsonSerializer.Serialize(new { Position = sourcePosition.ToString() }), JsonSerializer.Serialize(new { Position = targetPosition.ToString() }), ipAddress, clock.UtcNow), token);
            result = ToSummary(container);
        }, ct);
        return result;
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetConditionHistoryAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        if (container is null) return [];
        var (items, _) = await auditLogs.SearchAsync(new AuditLogSearchCriteria(null, null, nameof(Container), container.Id.ToString(), null, null), 1, 500, ct);
        return items.Where(item => item.Action is AuditAction.ReportDamage or AuditAction.Reclassify).Select(ToAuditDto).ToList();
    }

    private static IReadOnlyList<Guid> GetSlotIds(Block block, ContainerSize size, YardPosition position)
    {
        int[] bays;
        if (size == ContainerSize.Feet20)
        {
            bays = [position.Bay];
        }
        else
        {
            var pair = BayPair.FromEvenBay(position.Bay);
            bays = [pair.FirstOddBay, pair.SecondOddBay];
        }
        var ids = block.Slots
            .Where(slot => bays.Contains(slot.Position.Bay) &&
                slot.Position.Row == position.Row &&
                slot.Position.Tier == position.Tier)
            .Select(slot => slot.Id)
            .ToList();
        if (ids.Count != bays.Length)
            throw new DomainException(ErrorCodes.BusinessRule04, "One or more physical slots are missing from the block.");
        return ids;
    }

    private static LifecycleSummaryDto ToSummary(Container container) =>
        new(container.Number.Value, container.OpenStay?.Grade ?? ContainerGrade.A, container.Condition, container.OpenStay?.CurrentPosition?.ToString(), container.OpenStay is not null && container.OpenStay.Status != StayStatus.Released, null);

    private static AuditLogDto ToAuditDto(AuditLog item) =>
        new(item.Id, item.UserId, item.Username, item.Action, item.EntityName, item.EntityId, item.Description, item.OldValues, item.NewValues, item.IpAddress, item.OccurredAt);

    private static bool IsBlockedByHigherContainer(Block block, YardPosition position, ContainerSize size, Guid containerId)
    {
        int[] bays;
        if (size == ContainerSize.Feet20)
        {
            bays = [position.Bay];
        }
        else
        {
            var pair = BayPair.FromEvenBay(position.Bay);
            bays = [pair.FirstOddBay, pair.SecondOddBay];
        }
        return block.Slots.Any(slot =>
            slot.IsOccupied &&
            slot.ContainerId != containerId &&
            slot.Position.Row == position.Row &&
            slot.Position.Tier > position.Tier &&
            bays.Contains(slot.Position.Bay));
    }
}
