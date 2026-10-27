using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.Entities.LineOperators;
using CleanArchitecture.Domain.Entities.Orders;
using CleanArchitecture.Domain.Entities.Yard;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.DTOs.Rehandle;
using LocDang_DepotManagement.Application.Features.Relocations.Common;
using LocDang_DepotManagement.Application.Interfaces;
using MediatR;

namespace LocDang_DepotManagement.Application.Features.Relocations.Queries.GetRehandleContext;

public sealed record GetRehandleContextQuery(string? ContainerNumber, string? OrderNumber, Guid? DeliveryOrderId)
    : IRequest<RehandleContextDto?>;

public sealed class GetRehandleContextQueryHandler(
    IContainerRepository containers,
    IBlockRepository blocks,
    IMovementRepository movements,
    IDeliveryOrderRepository orders,
    ILineOperatorRepository lineOperators)
    : IRequestHandler<GetRehandleContextQuery, RehandleContextDto?>
{
    public async Task<RehandleContextDto?> Handle(GetRehandleContextQuery query, CancellationToken cancellationToken)
    {
        var containerNumber = query.ContainerNumber;
        var orderNumber = query.OrderNumber;
        var deliveryOrderId = query.DeliveryOrderId;

        DeliveryOrder? order = null;
        if (deliveryOrderId.HasValue && deliveryOrderId.Value != Guid.Empty)
        {
            order = await orders.GetByIdAsync(deliveryOrderId.Value, cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(orderNumber))
        {
            order = await orders.FindByOrderNumberAsync(orderNumber.Trim(), cancellationToken);
        }

        RehandleDeliveryOrderDto? orderDto = null;
        LineOperator? orderLineOp = null;
        if (order is not null)
        {
            orderLineOp = await lineOperators.GetByIdAsync(order.LineOperatorId, cancellationToken);
            var totalQty = order.Items.Sum(i => i.Quantity);
            var releasedQty = order.Items.Sum(i => i.ReleasedQuantity);
            orderDto = new RehandleDeliveryOrderDto(
                order.Id,
                order.OrderNumber,
                order.Customer.Name,
                order.Customer.TaxCode,
                orderLineOp?.Code,
                orderLineOp?.Name,
                order.Status,
                order.ExpiryDate,
                totalQty,
                releasedQty);
        }

        var candidates = new List<RehandleCandidateDto>();
        var allContainers = await containers.ListAsync(cancellationToken);
        var inYardContainers = allContainers
            .Where(c => c.OpenStay is not null && c.OpenStay.Status != StayStatus.Released && c.OpenStay.CurrentPosition is not null && !c.OpenStay.CurrentPosition.IsVirtual)
            .ToList();

        var candidatePool = inYardContainers.AsEnumerable();
        if (order is not null)
        {
            var validSizes = order.Items.Select(i => i.ContainerSize).Distinct().ToHashSet();
            var validTypes = order.Items.Select(i => i.ContainerType).Distinct().ToHashSet();
            candidatePool = inYardContainers.Where(c =>
                c.OwnerId == order.LineOperatorId &&
                validSizes.Contains(c.Size) &&
                validTypes.Contains(c.Type));
        }

        var blockCache = new Dictionary<string, Block>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in candidatePool)
        {
            var pos = c.OpenStay!.CurrentPosition!;
            if (!blockCache.TryGetValue(pos.BlockCode, out var b))
            {
                b = await blocks.FindByCodeAsync(pos.BlockCode, cancellationToken);
                if (b is not null) blockCache[pos.BlockCode] = b;
            }

            var blockingCount = b?.GetBlockingSlots(pos, c.Size, c.Id).Count ?? 0;
            candidates.Add(new RehandleCandidateDto(
                c.Id,
                c.Number.Value,
                c.Type,
                c.Size,
                c.OpenStay?.Grade,
                pos.ToString(),
                blockingCount,
                blockingCount == 0));
        }

        candidates = candidates.OrderBy(c => c.BlockingCount).ThenBy(c => c.ContainerNumber).ToList();

        Container? targetContainer = null;
        if (!string.IsNullOrWhiteSpace(containerNumber))
        {
            targetContainer = await containers.FindByNumberAsync(containerNumber.Trim(), cancellationToken);
        }
        else if (order is not null && candidates.Count > 0)
        {
            var candidateWithBlocker = candidates.FirstOrDefault(c => c.BlockingCount > 0) ?? candidates[0];
            targetContainer = inYardContainers.FirstOrDefault(c => c.Id == candidateWithBlocker.ContainerId);
        }

        if (targetContainer is null)
        {
            return new RehandleContextDto(
                null,
                [],
                [],
                orderDto,
                candidates,
                []);
        }

        var targetStay = targetContainer.OpenStay;
        var targetPosition = targetStay?.CurrentPosition;
        LineOperator? targetLineOp = null;
        if (targetContainer.OwnerId != Guid.Empty)
        {
            targetLineOp = await lineOperators.GetByIdAsync(targetContainer.OwnerId, cancellationToken);
        }

        var targetDto = new RehandleTargetDto(
            targetContainer.Id,
            targetContainer.Number.Value,
            targetLineOp?.Code,
            targetLineOp?.Name,
            targetContainer.Type,
            targetContainer.Size,
            targetContainer.Condition,
            targetStay?.Grade,
            targetPosition?.ToString(),
            targetPosition?.BlockCode,
            targetPosition?.Bay,
            targetPosition?.Row,
            targetPosition?.Tier,
            targetPosition?.IsVirtual ?? false);

        var blockers = new List<RehandleBlockerDto>();
        var column = new List<RehandleColumnSlotDto>();
        var suggestions = new List<RelocationPlanStepDto>();
        var targetSuggestions = new List<RelocationOptionDto>();

        if (targetPosition is not null && !targetPosition.IsVirtual)
        {
            if (!blockCache.TryGetValue(targetPosition.BlockCode, out var targetBlock))
            {
                targetBlock = await blocks.FindByCodeAsync(targetPosition.BlockCode, cancellationToken);
                if (targetBlock is not null) blockCache[targetPosition.BlockCode] = targetBlock;
            }

            if (targetBlock is not null)
            {
                var blockingSlots = targetBlock.GetBlockingSlots(targetPosition, targetContainer.Size, targetContainer.Id);
                var blockerIds = blockingSlots.Where(s => s.ContainerId.HasValue).Select(s => s.ContainerId!.Value).Distinct().ToList();
                var movementIds = blockingSlots.Where(s => !s.ContainerId.HasValue && s.ReservedForMovementId.HasValue)
                    .Select(s => s.ReservedForMovementId!.Value).Distinct().ToList();
                foreach (var mvId in movementIds)
                {
                    var mv = await movements.GetByIdAsync(mvId, cancellationToken);
                    if (mv is not null && !blockerIds.Contains(mv.ContainerId))
                    {
                        blockerIds.Add(mv.ContainerId);
                    }
                }

                var blockerContainers = await containers.GetByIdsAsync(blockerIds.ToArray(), cancellationToken);
                var blockerDict = blockerContainers.ToDictionary(b => b.Id);

                var allYardBlocks = (await blocks.ListAsync(cancellationToken)).ToList();
                targetSuggestions.AddRange(RelocationOptionHelper.GetOptionsForContainer(targetContainer, allYardBlocks));

                var groupedBlocking = blockingSlots.GroupBy(s => s.ContainerId ?? s.ReservedForMovementId!.Value);
                foreach (var grp in groupedBlocking)
                {
                    var bSlot = grp.First();
                    Container? blockerCont = null;
                    if (bSlot.ContainerId.HasValue && blockerDict.TryGetValue(bSlot.ContainerId.Value, out var found))
                    {
                        blockerCont = found;
                    }
                    else if (bSlot.ReservedForMovementId.HasValue)
                    {
                        var mv = await movements.GetByIdAsync(bSlot.ReservedForMovementId.Value, cancellationToken);
                        if (mv is not null && blockerDict.TryGetValue(mv.ContainerId, out var mvCont))
                        {
                            blockerCont = mvCont;
                        }
                    }

                    var isReserved = bSlot.ReservedForMovementId is not null && !bSlot.IsOccupied;
                    var blockerContId = blockerCont?.Id ?? Guid.Empty;
                    var blockerContNo = blockerCont?.Number.Value ?? "ĐÃ ĐẶT TRƯỚC";
                    var blockerSize = blockerCont?.Size ?? bSlot.OccupiedSize ?? ContainerSize.Feet20;
                    var blockerCondition = blockerCont?.Condition ?? ContainerCondition.Normal;
                    var blockerGrade = blockerCont?.OpenStay?.Grade;

                    blockers.Add(new RehandleBlockerDto(
                        blockerContId,
                        blockerContNo,
                        blockerSize,
                        blockerCondition,
                        blockerGrade,
                        bSlot.Position.ToString(),
                        isReserved ? "Đã đặt trước (Chờ chuyển đến)" : "Cần dời",
                        !isReserved));

                    if (blockerCont is not null && !isReserved)
                    {
                        var opts = RelocationOptionHelper.GetOptionsForContainer(blockerCont, allYardBlocks);
                        suggestions.Add(new RelocationPlanStepDto(
                            blockerCont.Id,
                            blockerCont.Number.Value,
                            bSlot.Position.ToString(),
                            opts));
                    }
                }

                // Build column representation for target position column
                for (var tier = 1; tier <= targetBlock.MaxTier; tier++)
                {
                    var slot = targetBlock.Slots.FirstOrDefault(s =>
                        s.Position.Bay == targetPosition.Bay &&
                        s.Position.Row == targetPosition.Row &&
                        s.Position.Tier == tier);

                    var slotPosition = $"{targetPosition.BlockCode}-{targetPosition.Bay:D2}-{targetPosition.Row:D2}-{tier:D2}";
                    if (slot is not null && (slot.IsOccupied || slot.ReservedForMovementId.HasValue))
                    {
                        var occId = slot.ContainerId ?? slot.ReservedForMovementId;
                        var contNo = "ĐÃ ĐẶT TRƯỚC";
                        ContainerSize? contSize = slot.OccupiedSize;
                        var status = slot.ReservedForMovementId.HasValue && !slot.IsOccupied ? "reserved" : "occupied";

                        if (slot.ContainerId.HasValue && blockerDict.TryGetValue(slot.ContainerId.Value, out var c))
                        {
                            contNo = c.Number.Value;
                            contSize = c.Size;
                        }
                        else if (slot.ContainerId == targetContainer.Id)
                        {
                            contNo = targetContainer.Number.Value;
                            contSize = targetContainer.Size;
                            status = "target";
                        }

                        column.Add(new RehandleColumnSlotDto(
                            tier,
                            slotPosition,
                            true,
                            occId,
                            contNo,
                            contSize,
                            status,
                            targetPosition.Bay));
                    }
                    else
                    {
                        column.Add(new RehandleColumnSlotDto(
                            tier,
                            slotPosition,
                            false,
                            null,
                            null,
                            null,
                            "empty",
                            targetPosition.Bay));
                    }
                }
            }
        }

        return new RehandleContextDto(
            targetDto,
            blockers,
            column,
            orderDto,
            candidates,
            suggestions,
            targetSuggestions);
    }
}
