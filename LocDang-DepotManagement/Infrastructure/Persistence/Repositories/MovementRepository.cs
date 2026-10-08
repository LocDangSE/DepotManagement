using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Movements;
using CleanArchitecture.Domain.ValueObjects;
using LocDang_DepotManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence.Repositories;

public sealed class MovementRepository(AppDbContext db)
    : Repository<ContainerMovement>(db), IMovementRepository
{
    public async Task<ContainerMovement?> GetPendingAsync(Guid containerId, CancellationToken ct = default) =>
        await Db.ContainerMovements.AsNoTracking()
            .Where(m => m.ContainerId == containerId && m.Status == MovementStatus.Pending)
            .OrderByDescending(m => m.CreatedAt)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<ContainerMovement>> ListByContainerAsync(Guid containerId, CancellationToken ct = default) =>
        await Db.ContainerMovements.AsNoTracking()
            .Where(m => m.ContainerId == containerId)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<YardPosition>> GetBlockingOptionsAsync(string blockCode, ContainerSize size, CancellationToken ct = default) =>
        await Db.YardSlots.AsNoTracking()
            .Where(slot => slot.Position.BlockCode == blockCode.Trim().ToUpper() && !slot.IsOccupied)
            .Select(slot => slot.Position)
            .ToListAsync(ct);
}
