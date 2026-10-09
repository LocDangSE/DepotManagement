using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Movements;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Movements;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class RelocationService(
    IContainerRepository containers,
    IBlockRepository blocks,
    IMovementRepository movements,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : IRelocationService
{
    public async Task<IReadOnlyList<RelocationOptionDto>> GetOptionsAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        if (container is null) return [];
        var currentPosition = container.OpenStay?.CurrentPosition;
        var allBlocks = await blocks.ListAsync(ct);
        return allBlocks
            .Where(block => !block.IsVirtual)
            .Where(block => block.CanAccept(container.Size))
            .OrderBy(block => block.Type == BlockType.Mixed)
            .ThenBy(block => block.Code)
            .Select(block => block.FindAvailablePosition(container.Size))
            .Where(position => position is not null)
            .Where(position => currentPosition is null || position != currentPosition)
            .Select(position => new RelocationOptionDto(position!.BlockCode, position.Bay, position.Row, position.Tier, true))
            .ToList();
    }

    public async Task<IReadOnlyList<BlockingContainerDto>> GetBlockingAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        var position = container?.OpenStay?.CurrentPosition;
        if (container is null || position is null || position.IsVirtual) return [];

        var block = await blocks.FindByCodeAsync(position.BlockCode, ct);
        if (block is null) return [];
        var occupiedBays = GetOccupiedBays(position, container.Size);
        var blockingSlots = block.Slots
            .Where(slot => slot.IsOccupied &&
                slot.ContainerId != container.Id &&
                slot.Position.Row == position.Row &&
                slot.Position.Tier > position.Tier &&
                occupiedBays.Contains(slot.Position.Bay))
            .GroupBy(slot => slot.ContainerId!.Value)
            .ToDictionary(group => group.Key, group => group.First().Position);
        var blockingContainers = await containers.GetByIdsAsync(blockingSlots.Keys.ToArray(), ct);
        return blockingContainers.Select(blocker => new BlockingContainerDto(
            blocker.Id,
            blocker.Number.Value,
            blockingSlots[blocker.Id].ToString(),
            blocker.Size)).ToList();
    }

    public async Task<RetrievalPlanDto?> GetPlanAsync(string containerNo, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct);
        if (container is null) return null;
        var blockers = await GetBlockingAsync(containerNo, ct);
        var steps = new List<RelocationPlanStepDto>(blockers.Count);
        foreach (var blocker in blockers)
        {
            var options = await GetOptionsAsync(blocker.ContainerNumber, ct);
            steps.Add(new RelocationPlanStepDto(blocker.ContainerId, blocker.ContainerNumber, blocker.Position, options));
        }
        return new RetrievalPlanDto(
            container.Number.Value,
            container.OpenStay?.CurrentPosition?.ToString(),
            blockers,
            steps);
    }

    public async Task<MovementDto> CreateAsync(string containerNo, RelocationRequest request, string? ipAddress, CancellationToken ct = default)
    {
        var container = await containers.FindByNumberAsync(containerNo, ct) ?? throw new DomainException(ErrorCodes.InvalidValue, "Container not found.");
        var stay = container.OpenStay ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container has no active stay.");
        if (stay.CurrentPosition is null) throw new DomainException(ErrorCodes.BusinessRule12, "Container has no current position.");

        var source = stay.CurrentPosition;
        if (source.IsVirtual)
            throw new DomainException(ErrorCodes.BusinessRule13, "Container is already in a virtual block.");
        if (!string.Equals(request.ContainerNumber, containerNo, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(request.FromBlockCode, source.BlockCode, StringComparison.OrdinalIgnoreCase) ||
            request.FromBay != source.Bay || request.FromRow != source.Row || request.FromTier != source.Tier)
            throw new DomainException(ErrorCodes.BusinessRule13, "Relocation source does not match the container's current position.");
        var target = YardPosition.Create(request.ToBlockCode, request.ToBay, request.ToRow, request.ToTier);
        var sourceBlock = await blocks.FindByCodeAsync(source.BlockCode, ct)
            ?? throw new DomainException(ErrorCodes.BusinessRule13, "Source block was not found.");
        var targetBlock = await blocks.FindByCodeAsync(target.BlockCode, ct)
            ?? throw new DomainException(ErrorCodes.BusinessRule13, "Target block was not found.");
        var virtualBlocks = (await blocks.ListAsync(ct))
            .Where(block => block.IsVirtual && block.CanAccept(container.Size))
            .OrderBy(block => block.Code)
            .ToArray();
        if (virtualBlocks.Length == 0)
            throw new DomainException(ErrorCodes.BusinessRule13, "No virtual block has capacity for relocation.");
        var movement = ContainerMovement.Create(container.Id, source, target, clock.UtcNow);
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var currentContainer = await containers.GetForUpdateByNumberAsync(containerNo, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Container not found.");
            var currentStay = currentContainer.OpenStay
                ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container has no active stay.");
            if (currentStay.Status == StayStatus.Released || currentStay.CurrentPosition != source)
                throw new DomainException(ErrorCodes.BusinessRule13, "Container position changed; reload before relocating.");

            var blockIds = new[] { sourceBlock.Id, targetBlock.Id }
                .Concat(virtualBlocks.Select(block => block.Id))
                .Distinct()
                .Order()
                .ToArray();
            var lockedBlocks = new Dictionary<Guid, Block>();
            foreach (var blockId in blockIds)
                lockedBlocks.Add(blockId, await blocks.GetForUpdateAsync(blockId, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule13, "A relocation block was not found."));

            var lockedSource = lockedBlocks[sourceBlock.Id];
            var lockedTarget = lockedBlocks[targetBlock.Id];
            var virtualBlock = virtualBlocks
                .Select(block => lockedBlocks[block.Id])
                .FirstOrDefault(block =>
                    block.IsVirtual &&
                    block.CanAccept(currentContainer.Size) &&
                    (block.VirtualCapacity is null || block.VirtualContainerIds.Count < block.VirtualCapacity))
                ?? throw new DomainException(ErrorCodes.BusinessRule13, "No virtual block has capacity for relocation.");
            var virtualPosition = YardPosition.Virtual(virtualBlock.Code);

            lockedTarget.Reserve(movement.Id, currentContainer.Size, target);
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
        var container = await containers.FindByNumberAsync(containerNo, ct) ?? throw new DomainException(ErrorCodes.InvalidValue, "Container not found.");
        if (movement.ContainerId != container.Id)
            throw new DomainException(ErrorCodes.BusinessRule13, "Movement does not belong to this container.");
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var currentContainer = await containers.GetForUpdateByNumberAsync(containerNo, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Container not found.");
            var currentStay = currentContainer.OpenStay
                ?? throw new DomainException(ErrorCodes.BusinessRule12, "Container has no active stay.");
            var currentMovement = await movements.GetByIdAsync(movementId, token)
                ?? throw new DomainException(ErrorCodes.BusinessRule13, "Movement was not found.");
            if (currentMovement.ContainerId != currentContainer.Id ||
                currentStay.Status == StayStatus.Released ||
                currentStay.CurrentPosition is not { IsVirtual: true } virtualPosition ||
                currentMovement.Status != MovementStatus.Pending)
                throw new DomainException(ErrorCodes.BusinessRule13, "Container is not awaiting this relocation.");

            var sourceSnapshot = await blocks.FindByCodeAsync(virtualPosition.BlockCode, token)
                ?? throw new DomainException(ErrorCodes.BusinessRule13, "Virtual source block was not found.");
            var targetSnapshot = await blocks.FindByCodeAsync(currentMovement.TargetPosition.BlockCode, token)
                ?? throw new DomainException(ErrorCodes.InvalidValue, "Target block not found.");
            var lockedBlocks = new Dictionary<Guid, Block>();
            foreach (var blockId in new[] { sourceSnapshot.Id, targetSnapshot.Id }.Distinct().Order())
                lockedBlocks.Add(blockId, await blocks.GetForUpdateAsync(blockId, token)
                    ?? throw new DomainException(ErrorCodes.BusinessRule13, "A relocation block was not found."));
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

    private static HashSet<int> GetOccupiedBays(YardPosition position, ContainerSize size)
    {
        if (size == ContainerSize.Feet20) return [position.Bay];
        var pair = BayPair.FromEvenBay(position.Bay);
        return [pair.FirstOddBay, pair.SecondOddBay];
    }
}
