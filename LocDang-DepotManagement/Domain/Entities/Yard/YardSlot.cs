using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.ValueObjects;

namespace CleanArchitecture.Domain.Entities.Yard;

public sealed class YardSlot
{
    private YardSlot(Guid id, YardPosition position) { Id = id; Position = position; }
    private YardSlot() { Position = null!; } // EF Core
    public Guid Id { get; private set; }
    public YardPosition Position { get; private set; }
    public bool IsOccupied { get; private set; }
    public Guid? ContainerId { get; private set; }
    public ContainerSize? OccupiedSize { get; private set; }
    public Guid? ReservedForMovementId { get; private set; }
    internal static YardSlot Create(YardPosition position) => new(Guid.NewGuid(), position);
    internal bool IsAvailable => !IsOccupied && ReservedForMovementId is null;
    internal void Reserve(Guid movementId)
    {
        if (movementId == Guid.Empty || !IsAvailable)
            throw new DomainException(ErrorCodes.BusinessRule13, "Yard slot is not available for reservation.");
        ReservedForMovementId = movementId;
    }
    internal void ReleaseReservation(Guid movementId)
    {
        if (ReservedForMovementId == movementId) ReservedForMovementId = null;
    }
    internal void Occupy(Guid containerId, ContainerSize size, Guid? movementId = null)
    {
        if (IsOccupied || (ReservedForMovementId is not null && ReservedForMovementId != movementId))
            throw new DomainException(ErrorCodes.BusinessRule04, "Yard slot is already occupied or reserved.");
        ReservedForMovementId = null;
        IsOccupied = true; ContainerId = containerId; OccupiedSize = size;
    }
    internal void Vacate()
    {
        IsOccupied = false; ContainerId = null; OccupiedSize = null;
    }
}
