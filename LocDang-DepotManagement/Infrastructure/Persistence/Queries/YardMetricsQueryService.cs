using CleanArchitecture.Domain.Constants.Enums;
using LocDang_DepotManagement.Application.DTOs.Yards;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Queries;

/// <summary>
/// Infrastructure implementation of IYardMetricsQueryService using EF Core DbContext.
/// Encapsulates multi-table aggregation queries for dashboard metrics.
/// </summary>
public sealed class YardMetricsQueryService(AppDbContext db, IDateTimeProvider clock) : IYardMetricsQueryService
{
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
}

