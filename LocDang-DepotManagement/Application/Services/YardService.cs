using System.Text.Json;
using CleanArchitecture.Domain;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;

namespace LocDang_DepotManagement.Application.Services;

public sealed class YardService(
    IBlockRepository blocks,
    IAuditLogRepository auditLogs,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : IYardService
{
    public async Task<IReadOnlyList<BlockSummaryDto>> ListBlocksAsync(CancellationToken ct = default)
    {
        var items = await blocks.ListAsync(ct);
        return items.Select(ToSummary).ToList();
    }

    public async Task<BlockDetailsDto?> GetBlockAsync(Guid blockId, CancellationToken ct = default)
    {
        var block = await blocks.GetByIdAsync(blockId, ct);
        return block is null ? null : ToDetails(block);
    }

    public async Task<BlockSummaryDto> CreateBlockAsync(BlockSummaryDto request, CancellationToken ct = default)
    {
        var block = request.IsVirtual
            ? Block.CreateVirtual(request.Code, request.Type, request.VirtualCapacity)
            : Block.Create(request.Code, request.Type, request.OddBayCount, request.RowCount, request.MaxTier);
        await blocks.AddAsync(block, ct);
        await auditLogs.AddAsync(AuditLog.Create(currentUser.UserId, currentUser.Username ?? "[system]", AuditAction.Create, nameof(Block), block.Id.ToString(), "Block created", null, JsonSerializer.Serialize(new { block.Code, block.Type, block.IsVirtual }), null, clock.UtcNow), ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ToSummary(block);
    }

    public async Task<BlockSummaryDto?> UpdateBlockAsync(Guid blockId, BlockSummaryDto request, CancellationToken ct = default)
    {
        BlockSummaryDto? result = null;
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var block = await blocks.GetForUpdateAsync(blockId, token);
            if (block is null) return;
            if (block.IsVirtual)
            {
                result = ToSummary(block);
                return;
            }
            if (request.Code.Trim().ToUpperInvariant() != block.Code ||
                request.Type != block.Type ||
                request.MaxTier != block.MaxTier)
                throw new DomainException(ErrorCodes.BusinessRule08, "Block code, type, and MaxTier cannot be changed.");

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
                throw new DomainException(ErrorCodes.BusinessRule03, "A block with containers or reserved slots cannot be deleted.");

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
        return block.Slots.Select(slot => new YardSlotDto(slot.Position.ToString(), slot.IsOccupied, slot.ContainerId, slot.OccupiedSize)).ToList();
    }

    public async Task<YardSlotDto?> GetLocationAsync(Guid blockId, int bay, int row, int tier, CancellationToken ct = default)
    {
        var block = await blocks.GetByIdAsync(blockId, ct);
        if (block is null) return null;
        if (block.IsVirtual) throw new DomainException(ErrorCodes.InvalidValue, "Virtual blocks do not have physical locations.");
        var position = YardPosition.Create(block.Code, bay, row, tier);
        if (bay > block.OddBayCount || row > block.RowCount || tier > block.MaxTier)
            throw new DomainException(ErrorCodes.InvalidValue, "Location is outside the block.");
        var slot = block.Slots.SingleOrDefault(item => item.Position.Equals(position));
        return slot is null
            ? new YardSlotDto(position.ToString(), false, null, null)
            : new YardSlotDto(position.ToString(), slot.IsOccupied, slot.ContainerId, slot.OccupiedSize);
    }

    private static BlockSummaryDto ToSummary(Block block) =>
        new(block.Id, block.Code, block.Type, block.OddBayCount, block.RowCount, block.MaxTier, block.IsVirtual, block.VirtualCapacity, block.Slots.Count, block.Slots.Count(slot => slot.IsOccupied));

    private static BlockDetailsDto ToDetails(Block block) =>
        new(block.Id, block.Code, block.Type, block.OddBayCount, block.RowCount, block.MaxTier, block.IsVirtual, block.VirtualCapacity,
            block.Slots.Select(slot => new YardSlotDto(slot.Position.ToString(), slot.IsOccupied, slot.ContainerId, slot.OccupiedSize)).ToList());
}
