using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.Entities.LineOperators;
using CleanArchitecture.Domain.Entities.Movements;
using CleanArchitecture.Domain.Entities.Orders;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.DTOs.Rehandle;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class RelocationService(
    IContainerRepository containers,
    IBlockRepository blocks,
    IMovementRepository movements,
    IAuditLogRepository auditLogs,
    IDeliveryOrderRepository orders,
    ILineOperatorRepository lineOperators,
    ICurrentUserService currentUser,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : IRelocationService
{
    private static IReadOnlyList<RelocationOptionDto> GetOptionsForContainer(
        Container container,
        IEnumerable<Block> yardBlocks)
    {
        var currentPosition = container.OpenStay?.CurrentPosition;
        var validOptions = new List<RelocationOptionDto>();
        var candidates = yardBlocks
            .Where(block => !block.IsVirtual)
            .Where(block => block.CanAccept(container.Size))
            .OrderBy(block => block.Type == BlockType.Mixed)
            .ThenBy(block => block.Code)
            .ToList();

        foreach (var block in candidates)
        {
            var pos = block.FindAvailablePosition(container.Size);
            if (pos is not null && (currentPosition is null || pos != currentPosition))
            {
                validOptions.Add(new RelocationOptionDto(pos.BlockCode, pos.Bay, pos.Row, pos.Tier, validOptions.Count == 0));
            }
        }

        return validOptions;
    }

    public async Task<IReadOnlyList<RelocationOptionDto>> GetOptionsAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        if (container is null) return [];
        var allBlocks = await blocks.ListAsync(ct);
        return GetOptionsForContainer(container, allBlocks);
    }

    public async Task<MovementDto?> GetPendingAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        if (container is null) return null;
        var movement = await movements.GetPendingAsync(container.Id, ct);
        return movement is null ? null : ToDto(movement);
    }

    public async Task<IReadOnlyList<BlockingContainerDto>> GetBlockingAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        var position = container?.OpenStay?.CurrentPosition;
        if (container is null || position is null || position.IsVirtual) return [];

        var block = await blocks.FindByCodeAsync(position.BlockCode, ct);
        if (block is null) return [];
        var blockingSlots = block.GetBlockingSlots(position, container.Size, container.Id);
        var containerIds = blockingSlots.Where(slot => slot.ContainerId.HasValue).Select(slot => slot.ContainerId!.Value).Distinct().ToList();
        var movementIds = blockingSlots.Where(slot => !slot.ContainerId.HasValue && slot.ReservedForMovementId.HasValue)
            .Select(slot => slot.ReservedForMovementId!.Value).Distinct().ToList();
        foreach (var mvId in movementIds)
        {
            var mv = await movements.GetByIdAsync(mvId, ct);
            if (mv is not null && !containerIds.Contains(mv.ContainerId))
            {
                containerIds.Add(mv.ContainerId);
            }
        }

        var blockingContainers = await containers.GetByIdsAsync(containerIds.ToArray(), ct);
        var containerDict = blockingContainers.ToDictionary(c => c.Id);

        var result = new List<BlockingContainerDto>();
        var groupedSlots = blockingSlots.GroupBy(s => s.ContainerId ?? s.ReservedForMovementId!.Value);
        foreach (var group in groupedSlots)
        {
            var slot = group.First();
            if (slot.ContainerId.HasValue && containerDict.TryGetValue(slot.ContainerId.Value, out var c))
            {
                result.Add(new BlockingContainerDto(c.Id, c.Number.Value, slot.Position.ToString(), c.Size));
            }
            else if (slot.ReservedForMovementId.HasValue)
            {
                var mv = await movements.GetByIdAsync(slot.ReservedForMovementId.Value, ct);
                if (mv is not null && containerDict.TryGetValue(mv.ContainerId, out var mvCont))
                {
                    result.Add(new BlockingContainerDto(mvCont.Id, mvCont.Number.Value, slot.Position.ToString(), mvCont.Size));
                }
                else
                {
                    result.Add(new BlockingContainerDto(Guid.Empty, "ĐÃ ĐẶT TRƯỚC", slot.Position.ToString(), slot.OccupiedSize ?? ContainerSize.Feet20));
                }
            }
        }
        return result;
    }

    public async Task<RetrievalPlanDto?> GetPlanAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        if (container is null) return null;
        var blockers = await GetBlockingAsync(containerNo, ct);
        var steps = new List<RelocationPlanStepDto>(blockers.Count);
        var allYardBlocks = (await blocks.ListAsync(ct)).ToList();
        var blockerContainers = await containers.GetByIdsAsync(blockers.Select(b => b.ContainerId).ToArray(), ct);
        var blockerDict = blockerContainers.ToDictionary(c => c.Id);

        foreach (var blocker in blockers)
        {
            blockerDict.TryGetValue(blocker.ContainerId, out var blockerCont);
            var options = blockerCont is not null
                ? GetOptionsForContainer(blockerCont, allYardBlocks)
                : await GetOptionsAsync(blocker.ContainerNumber, ct);

            var preferred = options.FirstOrDefault(o => o.IsPreferred) ?? options.FirstOrDefault();
            if (preferred is not null && blockerCont is not null)
            {
                var assignedBlock = allYardBlocks.FirstOrDefault(b => b.Code.Equals(preferred.BlockCode, StringComparison.OrdinalIgnoreCase));
                if (assignedBlock is not null)
                {
                    var assignedPos = YardPosition.Create(assignedBlock.Code, preferred.Bay, preferred.Row, preferred.Tier);
                    try
                    {
                        assignedBlock.Occupy(blocker.ContainerId, blockerCont.Size, assignedPos);
                    }
                    catch
                    {
                        // Ignore constraint violations during simulation
                    }
                }
            }

            steps.Add(new RelocationPlanStepDto(blocker.ContainerId, blocker.ContainerNumber, blocker.Position, options));
        }

        return new RetrievalPlanDto(
            container.Number.Value,
            container.OpenStay?.CurrentPosition?.ToString(),
            blockers,
            steps);
    }

    public async Task<RehandleContextDto?> GetRehandleContextAsync(string? containerNumber, string? orderNumber, Guid? deliveryOrderId, CancellationToken ct = default)
    {
        DeliveryOrder? order = null;
        if (deliveryOrderId.HasValue && deliveryOrderId.Value != Guid.Empty)
        {
            order = await orders.GetByIdAsync(deliveryOrderId.Value, ct);
        }
        else if (!string.IsNullOrWhiteSpace(orderNumber))
        {
            order = await orders.FindByOrderNumberAsync(orderNumber.Trim(), ct);
        }

        RehandleDeliveryOrderDto? orderDto = null;
        LineOperator? orderLineOp = null;
        if (order is not null)
        {
            orderLineOp = await lineOperators.GetByIdAsync(order.LineOperatorId, ct);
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
        var allContainers = await containers.ListAsync(ct);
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
                b = await blocks.FindByCodeAsync(pos.BlockCode, ct);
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
            targetContainer = await containers.FindByNumberAsync(containerNumber.Trim(), ct);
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
            targetLineOp = await lineOperators.GetByIdAsync(targetContainer.OwnerId, ct);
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
                targetBlock = await blocks.FindByCodeAsync(targetPosition.BlockCode, ct);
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
                    var mv = await movements.GetByIdAsync(mvId, ct);
                    if (mv is not null && !blockerIds.Contains(mv.ContainerId))
                    {
                        blockerIds.Add(mv.ContainerId);
                    }
                }

                var blockerContainers = await containers.GetByIdsAsync(blockerIds.ToArray(), ct);
                var blockerDict = blockerContainers.ToDictionary(b => b.Id);

                var allYardBlocks = (await blocks.ListAsync(ct)).ToList();
                targetSuggestions.AddRange(GetOptionsForContainer(targetContainer, allYardBlocks));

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
                        var mv = await movements.GetByIdAsync(bSlot.ReservedForMovementId.Value, ct);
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
                        var options = GetOptionsForContainer(blockerCont, allYardBlocks);
                        var preferred = options.FirstOrDefault(o => o.IsPreferred) ?? options.FirstOrDefault();
                        if (preferred is not null)
                        {
                            var assignedBlock = allYardBlocks.FirstOrDefault(b => b.Code.Equals(preferred.BlockCode, StringComparison.OrdinalIgnoreCase));
                            if (assignedBlock is not null)
                            {
                                var assignedPos = YardPosition.Create(assignedBlock.Code, preferred.Bay, preferred.Row, preferred.Tier);
                                try
                                {
                                    assignedBlock.Occupy(blockerCont.Id, blockerCont.Size, assignedPos);
                                }
                                catch
                                {
                                    // Ignore constraint violations during simulation
                                }
                            }
                        }

                        suggestions.Add(new RelocationPlanStepDto(
                            blockerCont.Id,
                            blockerCont.Number.Value,
                            bSlot.Position.ToString(),
                            options));
                    }
                }

                int[] occupiedBays;
                if (targetContainer.Size == ContainerSize.Feet20)
                {
                    occupiedBays = [targetPosition.Bay];
                }
                else
                {
                    var pair = targetPosition.Bay % 2 == 0
                        ? BayPair.FromEvenBay(targetPosition.Bay)
                        : BayPair.FromOddBay(targetPosition.Bay);
                    occupiedBays = [Math.Min(pair.FirstOddBay, pair.SecondOddBay), Math.Max(pair.FirstOddBay, pair.SecondOddBay)];
                }

                for (var tier = targetBlock.MaxTier; tier >= 1; tier--)
                {
                    foreach (var bay in occupiedBays)
                    {
                        var matchingSlot = targetBlock.Slots.FirstOrDefault(s =>
                            s.Position.Bay == bay &&
                            s.Position.Row == targetPosition.Row &&
                            s.Position.Tier == tier);

                        var slotPosition = $"{targetBlock.Code}-{bay:D2}{targetPosition.Row:D2}{tier:D2}";
                        if (matchingSlot is not null && matchingSlot.ReservedForMovementId is not null && !matchingSlot.IsOccupied)
                        {
                            var occId = matchingSlot.ContainerId;
                            var blocker = occId.HasValue && blockerDict.TryGetValue(occId.Value, out var b) ? b : null;
                            var contNo = blocker?.Number.Value ?? "ĐÃ ĐẶT TRƯỚC";
                            var contSize = blocker?.Size ?? matchingSlot.OccupiedSize ?? ContainerSize.Feet20;

                            column.Add(new RehandleColumnSlotDto(
                                tier,
                                slotPosition,
                                false,
                                occId,
                                contNo,
                                contSize,
                                "reserved",
                                bay));
                        }
                        else if (matchingSlot is not null && matchingSlot.IsOccupied && matchingSlot.ContainerId.HasValue)
                        {
                            var occId = matchingSlot.ContainerId.Value;
                            string status;
                            string contNo;
                            ContainerSize contSize;

                            if (occId == targetContainer.Id)
                            {
                                status = "target";
                                contNo = targetContainer.Number.Value;
                                contSize = targetContainer.Size;
                            }
                            else if (blockerContainers.Any(b => b.Id == occId))
                            {
                                status = "blocking";
                                var b = blockerContainers.First(x => x.Id == occId);
                                contNo = b.Number.Value;
                                contSize = b.Size;
                            }
                            else
                            {
                                status = "normal";
                                var other = inYardContainers.FirstOrDefault(x => x.Id == occId);
                                contNo = other?.Number.Value ?? "CONTAINER";
                                contSize = other?.Size ?? ContainerSize.Feet20;
                            }

                            column.Add(new RehandleColumnSlotDto(
                                tier,
                                slotPosition,
                                true,
                                occId,
                                contNo,
                                contSize,
                                status,
                                bay));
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
                                bay));
                        }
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

    public async Task<MovementDto> CreateAsync(string containerNo, RelocationRequest request, string? ipAddress, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct) ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
        var stay = container.OpenStay ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container không có lượt lưu bãi (Stay) đang hoạt động.");
        if (stay.CurrentPosition is null) throw new DomainException(ErrorCodes.BusinessRule12, "Container chưa có vị trí hiện tại trong bãi.");

        var source = stay.CurrentPosition;
        if (source.IsVirtual)
            throw new DomainException(ErrorCodes.BusinessRule13, "Container đã ở trong một block ảo.");
        if (!string.Equals(request.ContainerNumber, containerNo, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(request.FromBlockCode, source.BlockCode, StringComparison.OrdinalIgnoreCase) ||
            request.FromBay != source.Bay || request.FromRow != source.Row || request.FromTier != source.Tier)
            throw new DomainException(ErrorCodes.BusinessRule13, "Vị trí nguồn đảo chuyển không khớp với vị trí hiện tại của container.");
        var target = YardPosition.Create(request.ToBlockCode, request.ToBay, request.ToRow, request.ToTier);
        var sourceBlock = await blocks.FindByCodeAsync(source.BlockCode, ct)
            ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy block nguồn.");
        var targetBlock = await blocks.FindByCodeAsync(target.BlockCode, ct)
            ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy block đích.");
        var virtualBlocks = (await blocks.ListAsync(ct))
            .Where(block => block.IsVirtual && block.CanAccept(container.Size))
            .OrderBy(block => block.Code)
            .ToArray();
        if (virtualBlocks.Length == 0)
            throw new DomainException(ErrorCodes.BusinessRule13, "Không có block ảo nào còn đủ sức chứa để đảo chuyển.");
        var movement = ContainerMovement.Create(container.Id, source, target, clock.UtcNow);
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var currentContainer = await containers.GetForUpdateByNumberAsync(containerNo, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
            var currentStay = currentContainer.OpenStay
                ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container không có lượt lưu bãi (Stay) đang hoạt động.");
            if (currentStay.Status == StayStatus.Released || currentStay.CurrentPosition != source)
                throw new DomainException(ErrorCodes.BusinessRule13, "Vị trí container đã thay đổi; vui lòng tải lại trước khi đảo chuyển.");

            var blockIds = new[] { sourceBlock.Id, targetBlock.Id }
                .Concat(virtualBlocks.Select(block => block.Id))
                .Distinct()
                .Order()
                .ToArray();
            var lockedBlocks = new Dictionary<Guid, Block>();
            foreach (var blockId in blockIds)
                lockedBlocks.Add(blockId, await blocks.GetForUpdateAsync(blockId, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy block đảo chuyển."));

            var lockedSource = lockedBlocks[sourceBlock.Id];
            var lockedTarget = lockedBlocks[targetBlock.Id];
            if (lockedSource.GetBlockingSlots(source, currentContainer.Size, currentContainer.Id).Count > 0)
                throw new DomainException(ErrorCodes.BusinessRule13, "Các container đang chồng phía trên phải được đảo chuyển trước khi di chuyển.");

            var virtualBlock = virtualBlocks
                .Select(block => lockedBlocks[block.Id])
                .FirstOrDefault(block =>
                    block.IsVirtual &&
                    block.CanAccept(currentContainer.Size) &&
                    (block.VirtualCapacity is null || block.VirtualContainerIds.Count < block.VirtualCapacity))
                ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không có block ảo nào còn đủ sức chứa để đảo chuyển.");
            var virtualPosition = YardPosition.Virtual(virtualBlock.Code);

            lockedTarget.Reserve(movement.Id, currentContainer.Size, target, currentContainer.Id);
            lockedSource.Vacate(currentContainer.Id);
            virtualBlock.Occupy(currentContainer.Id, currentContainer.Size, virtualPosition);
            currentContainer.Relocate(virtualPosition);
            blocks.Update(lockedSource);
            blocks.Update(lockedTarget);
            blocks.Update(virtualBlock);
            containers.Update(currentContainer);
            await movements.AddAsync(movement, token);
            await auditLogs.AddAsync(CleanArchitecture.Domain.Entities.Audits.AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Relocate, nameof(ContainerMovement), movement.Id.ToString(), "Relocation requested", JsonSerializer.Serialize(new { Position = source.ToString() }), JsonSerializer.Serialize(new { Position = target.ToString() }), ipAddress, clock.UtcNow), token);
        }, ct);
        return ToDto(movement);
    }

    public async Task<MovementDto?> CompleteAsync(string containerNo, Guid movementId, string? ipAddress, CancellationToken ct = default)
    {
        var movement = await movements.GetByIdAsync(movementId, ct);
        if (movement is null) return null;
        var container = await containers.FindByNumberAsync(containerNo, ct) ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
        if (movement.ContainerId != container.Id)
            throw new DomainException(ErrorCodes.BusinessRule13, "Lượt di chuyển không thuộc về container này.");
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var currentContainer = await containers.GetForUpdateByNumberAsync(containerNo, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy container.");
            var currentStay = currentContainer.OpenStay
                ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container không có lượt lưu bãi (Stay) đang hoạt động.");
            var currentMovement = await movements.GetByIdAsync(movementId, token)
                ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy thông tin di chuyển.");
            if (currentMovement.ContainerId != currentContainer.Id ||
                currentStay.Status == StayStatus.Released ||
                currentStay.CurrentPosition is not { IsVirtual: true } virtualPosition ||
                currentMovement.Status != MovementStatus.Pending)
                throw new DomainException(ErrorCodes.BusinessRule13, "Container không ở trạng thái chờ đảo chuyển này.");

            var sourceSnapshot = await blocks.FindByCodeAsync(virtualPosition.BlockCode, token)
                ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy block ảo nguồn.");
            var targetSnapshot = await blocks.FindByCodeAsync(currentMovement.TargetPosition.BlockCode, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Không tìm thấy block đích.");
            var lockedBlocks = new Dictionary<Guid, Block>();
            foreach (var blockId in new[] { sourceSnapshot.Id, targetSnapshot.Id }.Distinct().Order())
                lockedBlocks.Add(blockId, await blocks.GetForUpdateAsync(blockId, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule13, "Không tìm thấy block đảo chuyển."));
            var sourceBlock = lockedBlocks[sourceSnapshot.Id];
            var targetBlock = lockedBlocks[targetSnapshot.Id];

            sourceBlock.Vacate(currentContainer.Id);
            targetBlock.Occupy(currentContainer.Id, currentContainer.Size, currentMovement.TargetPosition, currentMovement.Id);
            currentContainer.Relocate(currentMovement.TargetPosition);
            currentMovement.Complete(clock.UtcNow);
            blocks.Update(sourceBlock);
            blocks.Update(targetBlock);
            containers.Update(currentContainer);
            movements.Update(currentMovement);
            await auditLogs.AddAsync(CleanArchitecture.Domain.Entities.Audits.AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Relocate, nameof(ContainerMovement), currentMovement.Id.ToString(), "Relocation completed", JsonSerializer.Serialize(new { Position = currentMovement.SourcePosition.ToString() }), JsonSerializer.Serialize(new { Position = currentMovement.TargetPosition.ToString() }), ipAddress, clock.UtcNow), token);
        }, ct);
        var updatedMovement = await movements.GetByIdAsync(movementId, ct);
        return updatedMovement is null ? null : ToDto(updatedMovement);
    }

    private static MovementDto ToDto(ContainerMovement movement) =>
        new(movement.Id, movement.ContainerId, movement.Status, movement.SourcePosition.ToString(), movement.TargetPosition.ToString(), movement.CreatedAt, movement.CompletedAt);

}
