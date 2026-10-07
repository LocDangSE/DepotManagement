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
    internal static YardSlot Create(YardPosition position) => new(Guid.NewGuid(), position);
    internal void Occupy(Guid containerId, ContainerSize size)
    {
        if (IsOccupied) throw new DomainException(ErrorCodes.BusinessRule04, "Yard slot is already occupied.");
        IsOccupied = true; ContainerId = containerId; OccupiedSize = size;
    }
    internal void Vacate()
    {
        IsOccupied = false; ContainerId = null; OccupiedSize = null;
    }
}
