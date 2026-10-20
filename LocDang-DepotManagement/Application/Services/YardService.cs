using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.Entities.Orders;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using CleanArchitecture.Infrastructure.Persistence;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LocDang_DepotManagement.Application.Services;

public sealed class YardService(
    IBlockRepository blocks,
    IContainerRepository containers,
    AppDbContext db,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : IYardService
{
    public YardService(
        IBlockRepository blocks,
        IAuditLogRepository auditLogs,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork)
        : this(blocks, null!, null!, auditLogs, currentUser, clock, unitOfWork)
    {
    }

    public async Task<IReadOnlyList<BlockSummaryDto>> ListBlocksAsync(string? type = null, string? search = null, CancellationToken ct = default)
    {
        var items = await blocks.SearchBlocksAsync(type, search, ct);
        return items.Select(ToSummary).ToList();
    }

    public async Task<BlockDetailsDto?> GetBlockAsync(Guid blockId, CancellationToken ct = default)
    {
        var block = await blocks.GetByIdAsync(blockId, ct);
        return block is null ? null : ToDetails(block);
    }

    public async Task<BlockSummaryDto> CreateBlockAsync(BlockSummaryDto request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            throw new DomainException(ErrorCodes.BusinessRule06, "Mã block là bắt buộc.");
        if (request.Code.Contains('-'))
            throw new DomainException(ErrorCodes.BusinessRule06, "Mã block không được chứa dấu gạch ngang '-'.");

        if (request.IsVirtual)
        {
            if (!request.VirtualCapacity.HasValue || request.VirtualCapacity.Value <= 0)
                throw new DomainException(ErrorCodes.BusinessRule06, "Sức chứa của block ảo phải là một số nguyên dương.");

            if (request.OddBayCount > 0 || request.RowCount > 0 || request.MaxTier > 0)
                throw new DomainException(ErrorCodes.BusinessRule06, "Block ảo không thể có kích thước vật lý (bay, row, tier).");

            var block = Block.CreateVirtual(request.Code, request.Type == 0 ? BlockType.Mixed : request.Type, request.VirtualCapacity);
            await blocks.AddAsync(block, ct);
            await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Create, nameof(Block), block.Id.ToString(), "Virtual block created", null, JsonSerializer.Serialize(new { block.Code, block.Type, block.IsVirtual, block.VirtualCapacity }), null, clock.UtcNow), ct);
            await unitOfWork.SaveChangesAsync(ct);
            return ToSummary(block);
        }
        else
        {
            if (request.VirtualCapacity.HasValue && request.VirtualCapacity.Value > 0)
                throw new DomainException(ErrorCodes.BusinessRule06, "Block vật lý không được có tọa độ ảo.");

            if (request.OddBayCount < 1 || request.RowCount < 1 || request.MaxTier < 1)
                throw new DomainException(ErrorCodes.BusinessRule06, "Block vật lý phải có kích thước hợp lệ (bay, row, tier).");

            if (request.Type == BlockType.Only40 && request.OddBayCount % 2 != 0)
                throw new DomainException(ErrorCodes.BusinessRule08, "Block chứa container 40ft phải có số lượng bay chẵn.");

            var block = Block.Create(request.Code, request.Type, request.OddBayCount, request.RowCount, request.MaxTier);
            await blocks.AddAsync(block, ct);
            await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Create, nameof(Block), block.Id.ToString(), "Block created", null, JsonSerializer.Serialize(new { block.Code, block.Type, block.IsVirtual }), null, clock.UtcNow), ct);
            await unitOfWork.SaveChangesAsync(ct);
            return ToSummary(block);
        }
    }

    public async Task<BlockSummaryDto?> UpdateBlockAsync(Guid blockId, BlockSummaryDto request, CancellationToken ct = default)
    {
        BlockSummaryDto? result = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var block = await blocks.GetForUpdateAsync(blockId, token);
            if (block is null) return;
            if (block.IsVirtual)
                throw new DomainException(ErrorCodes.BusinessRule08, "Không thể thay đổi kích thước của block ảo.");

            if (request.Code.Trim().ToUpperInvariant() != block.Code ||
                request.Type != block.Type ||
                request.MaxTier != block.MaxTier)
                throw new DomainException(ErrorCodes.BusinessRule08, "Mã block, loại block và MaxTier không thể thay đổi.");

            var oldDimensions = JsonSerializer.Serialize(new { block.OddBayCount, block.RowCount, block.MaxTier });
            block.Resize(request.OddBayCount, request.RowCount);
            blocks.Update(block);
            var newDimensions = JsonSerializer.Serialize(new { block.OddBayCount, block.RowCount, block.MaxTier });
            await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Update, nameof(Block), block.Id.ToString(), "Block dimensions updated", oldDimensions, newDimensions, null, clock.UtcNow), token);
            result = ToSummary(block);
        }, ct);
        return result;
    }

    public async Task<bool> DeleteBlockAsync(Guid blockId, CancellationToken ct = default)
    {
        var deleted = false;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var block = await blocks.GetForUpdateAsync(blockId, token);
            if (block is null) return;
            if (block.Slots.Any(slot => slot.IsOccupied || slot.ReservedForMovementId is not null) ||
                block.VirtualContainerIds.Count != 0)
                throw new DomainException(ErrorCodes.BusinessRule03, "Không thể xóa block đang chứa container hoặc có slot đã đặt trước.");

            blocks.Remove(block);
            await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Delete, nameof(Block), block.Id.ToString(), "Block deleted", JsonSerializer.Serialize(new { block.Code }), null, null, clock.UtcNow), token);
            deleted = true;
        }, ct);
        return deleted;
    }

    public async Task<IReadOnlyList<YardSlotDto>> ListLocationsAsync(Guid blockId, CancellationToken ct = default)
    {
        var block = await blocks.GetByIdAsync(blockId, ct);
        if (block is null) return [];
        return block.Slots.Select(slot => new YardSlotDto(
            slot.Position.ToString(),
            slot.IsOccupied,
            slot.ContainerId,
            slot.OccupiedSize,
            slot.ReservedForMovementId is not null,
            slot.ReservedForMovementId)).ToList();
    }

    public async Task<YardSlotDto?> GetLocationAsync(Guid blockId, int bay, int row, int tier, CancellationToken ct = default)
    {
        var block = await blocks.GetByIdAsync(blockId, ct);
        if (block is null) return null;
        if (block.IsVirtual) throw new DomainException(ErrorCodes.InvalidValue, "Block ảo không có vị trí vật lý.");
        var position = YardPosition.Create(block.Code, bay, row, tier);
        if (bay > block.MaxOddBay || row > block.RowCount || tier > block.MaxTier)
            throw new DomainException(ErrorCodes.InvalidValue, "Vị trí nằm ngoài phạm vi của block.");
        var slot = block.Slots.SingleOrDefault(item => item.Position.Equals(position));
        return slot is null
            ? new YardSlotDto(position.ToString(), false, null, null, false, null)
            : new YardSlotDto(position.ToString(), slot.IsOccupied, slot.ContainerId, slot.OccupiedSize, slot.ReservedForMovementId is not null, slot.ReservedForMovementId);
    }

    public async Task<IReadOnlyList<BlockContainerDto>> ListVirtualBlockContainersAsync(Guid blockId, CancellationToken ct = default)
    {
        var block = await blocks.GetByIdAsync(blockId, ct);
        if (block is null) return [];

        if (!block.IsVirtual)
        {
            var occupiedContainerIds = block.Slots
                .Where(s => s.IsOccupied && s.ContainerId.HasValue)
                .Select(s => s.ContainerId!.Value)
                .Distinct()
                .ToList();

            if (occupiedContainerIds.Count == 0) return [];
            var physicalContainers = await containers.GetByIdsAsync(occupiedContainerIds, ct);
            return physicalContainers.Select(c => new BlockContainerDto(
                c.Id,
                c.Number.Value,
                c.Size,
                c.OpenStay?.Grade,
                c.Condition,
                c.OpenStay?.Inbound.OccurredOn
            )).ToList();
        }

        if (block.VirtualContainerIds.Count == 0) return [];

        var vContainers = await containers.GetByIdsAsync(block.VirtualContainerIds, ct);
        return vContainers.Select(c => new BlockContainerDto(
            c.Id,
            c.Number.Value,
            c.Size,
            c.OpenStay?.Grade,
            c.Condition,
            c.OpenStay?.Inbound.OccurredOn
        )).ToList();
    }

    public async Task<YardSummaryDto> GetSummaryAsync(CancellationToken ct = default)
    {
        var allBlocks = await db.Blocks.AsNoTracking().ToListAsync(ct);
        var totalBlocks = allBlocks.Count;
        var only20Blocks = allBlocks.Count(b => b.Type == BlockType.Only20 && !b.IsVirtual);
        var only40Blocks = allBlocks.Count(b => b.Type == BlockType.Only40 && !b.IsVirtual);
        var mixedBlocks = allBlocks.Count(b => b.Type == BlockType.Mixed && !b.IsVirtual);
        var virtualBlocks = allBlocks.Count(b => b.IsVirtual);

        var physicalTotalSlots = await db.YardSlots.CountAsync(s => !s.Position.IsVirtual, ct);
        var physicalOccupiedSlots = await db.YardSlots.CountAsync(s => !s.Position.IsVirtual && s.IsOccupied, ct);
        var virtualCapacity = allBlocks.Where(b => b.IsVirtual).Sum(b => b.VirtualCapacity ?? 0);
        var virtualOccupiedSlots = allBlocks.Where(b => b.IsVirtual).Sum(b => b.VirtualContainerIds.Count);

        var totalSlots = physicalTotalSlots + virtualCapacity;
        var occupiedSlots = physicalOccupiedSlots + virtualOccupiedSlots;
        var occupancyRate = totalSlots > 0 ? Math.Round((double)occupiedSlots * 100.0 / totalSlots, 1) : 0.0;

        var containersInYard = await db.Containers.AsNoTracking()
            .Where(c => c.Stays.Any(s => s.Status != StayStatus.Released))
            .Select(c => c.Size)
            .ToListAsync(ct);

        var totalContainers = containersInYard.Count;
        var feet20Containers = containersInYard.Count(s => s == ContainerSize.Feet20);
        var feet40Containers = containersInYard.Count(s => s == ContainerSize.Feet40);

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var activeOrders = await db.DeliveryOrders.AsNoTracking()
            .Where(o => o.Status == DeliveryOrderStatus.Active)
            .ToListAsync(ct);

        var activeOrderCount = activeOrders.Count;
        var expiringSoonCount = activeOrders.Count(o => o.ExpiryDate <= today.AddDays(3));

        var startOfToday = new DateTimeOffset(clock.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
        var gateInToday = await db.AuditLogs.CountAsync(a => a.Action == AuditAction.GateIn && a.OccurredAt >= startOfToday, ct);
        var gateOutToday = await db.AuditLogs.CountAsync(a => a.Action == AuditAction.GateOut && a.OccurredAt >= startOfToday, ct);

        return new YardSummaryDto(
            new YardBlockMetricsDto(totalBlocks, only20Blocks, only40Blocks, mixedBlocks, virtualBlocks),
            new YardSlotMetricsDto(totalSlots, occupiedSlots, physicalTotalSlots, physicalOccupiedSlots, virtualCapacity, virtualOccupiedSlots, occupancyRate),
            new YardContainerMetricsDto(totalContainers, feet20Containers, feet40Containers),
            new YardOrderMetricsDto(activeOrderCount, expiringSoonCount),
            new YardGateMetricsDto(gateInToday, gateOutToday)
        );
    }

    public async Task<YardSlotDto> PlaceContainerAsync(YardPlacementRequest request, string? ipAddress = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.BlockCode))
            throw new DomainException(ErrorCodes.InvalidValue, "Mã block là bắt buộc.");

        var blockSnapshot = await blocks.FindByCodeAsync(request.BlockCode, ct)
            ?? throw new KeyNotFoundException($"Không tìm thấy block {request.BlockCode}.");

        if (blockSnapshot.IsVirtual)
            throw new DomainException(ErrorCodes.BusinessRule04, "Không thể đặt container trực tiếp vào block ảo bằng tọa độ slot.");

        var containerNumber = request.ContainerNumber?.Trim().ToUpperInvariant()
            ?? throw new DomainException(ErrorCodes.InvalidValue, "Số container là bắt buộc.");

        var container = await containers.FindByNumberAsync(containerNumber, ct)
            ?? throw new KeyNotFoundException($"Không tìm thấy container {containerNumber}.");

        YardSlotDto? resultSlot = null;

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var block = await blocks.GetForUpdateAsync(blockSnapshot.Id, token)
                ?? throw new KeyNotFoundException($"Không tìm thấy block {request.BlockCode}.");

            var lockedContainer = await containers.GetForUpdateByNumberAsync(containerNumber, token)
                ?? throw new KeyNotFoundException($"Không tìm thấy container {containerNumber}.");

            if (!block.CanAccept(lockedContainer.Size))
                throw new DomainException(ErrorCodes.BusinessRule01, "Block không thể tiếp nhận kích thước container này.");

            var position = YardPosition.Create(block.Code, request.Bay, request.Row, request.Tier);

            int[] checkBays = lockedContainer.Size == ContainerSize.Feet20
                ? [position.Bay]
                : [BayPair.FromEvenBay(position.Bay).FirstOddBay, BayPair.FromEvenBay(position.Bay).SecondOddBay];

            if (checkBays.Any(b => !block.IsSlotFree(YardPosition.Create(block.Code, b, position.Row, position.Tier))))
                throw new DomainException("SLOT_ALREADY_OCCUPIED", "Vị trí đã bị chiếm.");

            block.Occupy(lockedContainer.Id, lockedContainer.Size, position);

            var slotIds = GetSlotIds(block, lockedContainer.Size, position);
            if (await containers.AssignSlotsAsync(slotIds, lockedContainer.Id, lockedContainer.Size, token) != slotIds.Count)
                throw new DomainException("SLOT_ALREADY_OCCUPIED", "Vị trí đã bị chiếm bởi tác vụ khác.");

            var now = clock.UtcNow;
            if (lockedContainer.OpenStay is null || lockedContainer.OpenStay.Status == StayStatus.Released)
            {
                lockedContainer.GateIn(lockedContainer.OwnerId, ContainerGrade.A, lockedContainer.Condition, TransportInfo.Create(TransportKind.Truck, "YARD-PLACE", now));
            }
            lockedContainer.PlaceAt(position);

            containers.Update(lockedContainer);
            blocks.Update(block);

            await auditLogs.AddAsync(
                AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]",
                    AuditAction.GateIn, nameof(Container), lockedContainer.Id.ToString(), $"Container placed at {position}",
                    null, JsonSerializer.Serialize(new { Position = position.ToString() }), ipAddress, now),
                token);

            resultSlot = new YardSlotDto(position.ToString(), true, lockedContainer.Id, lockedContainer.Size);
        }, ct);

        return resultSlot!;
    }

    private static List<Guid> GetSlotIds(Block block, ContainerSize size, YardPosition position)
    {
        int[] bays = size == ContainerSize.Feet20
            ? [position.Bay]
            : [BayPair.FromEvenBay(position.Bay).FirstOddBay, BayPair.FromEvenBay(position.Bay).SecondOddBay];

        var ids = block.Slots
            .Where(slot => bays.Contains(slot.Position.Bay) &&
                slot.Position.Row == position.Row &&
                slot.Position.Tier == position.Tier)
            .Select(slot => slot.Id)
            .ToList();

        if (ids.Count != bays.Length)
            throw new DomainException(ErrorCodes.BusinessRule04, "Một hoặc nhiều slot vật lý bị thiếu trong block.");

        return ids;
    }

    private static BlockSummaryDto ToSummary(Block block) =>
        new(block.Id, block.Code, block.Type, block.OddBayCount, block.RowCount, block.MaxTier, block.IsVirtual, block.VirtualCapacity, block.Slots.Count, block.Slots.Count(slot => slot.IsOccupied));

    private static BlockDetailsDto ToDetails(Block block) =>
        new(block.Id, block.Code, block.Type, block.OddBayCount, block.RowCount, block.MaxTier, block.IsVirtual, block.VirtualCapacity,
            block.Slots.Select(slot => new YardSlotDto(
                slot.Position.ToString(),
                slot.IsOccupied,
                slot.ContainerId,
                slot.OccupiedSize,
                slot.ReservedForMovementId is not null,
                slot.ReservedForMovementId)).ToList());
}
