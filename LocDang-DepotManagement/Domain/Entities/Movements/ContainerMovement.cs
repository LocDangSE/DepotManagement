using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.ValueObjects;

namespace CleanArchitecture.Domain.Entities.Movements;

public sealed class ContainerMovement
{
    private ContainerMovement(
        Guid id,
        Guid containerId,
        MovementStatus status,
        YardPosition sourcePosition,
        YardPosition targetPosition,
        DateTimeOffset createdAt)
    {
        Id = id;
        ContainerId = containerId;
        Status = status;
        SourcePosition = sourcePosition;
        TargetPosition = targetPosition;
        CreatedAt = createdAt;
    }

    private ContainerMovement() { SourcePosition = null!; TargetPosition = null!; }

    public Guid Id { get; private set; }
    public Guid ContainerId { get; private set; }
    public MovementStatus Status { get; private set; }
    public YardPosition SourcePosition { get; private set; }
    public YardPosition TargetPosition { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public static ContainerMovement Create(Guid containerId, YardPosition sourcePosition, YardPosition targetPosition, DateTimeOffset createdAt)
    {
        if (containerId == Guid.Empty) throw new DomainException(ErrorCodes.InvalidValue, "Container is required.");
        ArgumentNullException.ThrowIfNull(sourcePosition);
        ArgumentNullException.ThrowIfNull(targetPosition);
        return new ContainerMovement(Guid.NewGuid(), containerId, MovementStatus.Pending, sourcePosition, targetPosition, createdAt);
    }

    public void Complete(DateTimeOffset completedAt)
    {
        if (Status != MovementStatus.Pending)
            throw new DomainException(ErrorCodes.BusinessRule13, "Movement cannot be completed.");

        Status = MovementStatus.Completed;
        CompletedAt = completedAt;
    }

    public void Cancel()
    {
        if (Status != MovementStatus.Pending)
            throw new DomainException(ErrorCodes.BusinessRule13, "Movement cannot be cancelled.");

        Status = MovementStatus.Cancelled;
    }
}
