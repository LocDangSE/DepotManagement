using System.Collections.ObjectModel;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;

namespace CleanArchitecture.Domain.Entities.Containers;

public sealed class ContainerStay
{
    private readonly List<YardPosition> positionHistory = [];
    private readonly ReadOnlyCollection<YardPosition> readOnlyPositionHistory;
    private ContainerStay(Guid id, Guid lineOperatorId, ContainerGrade grade, ContainerCondition condition, TransportInfo inbound) { Id = id; LineOperatorId = lineOperatorId; Grade = grade; Condition = condition; Inbound = inbound; Status = StayStatus.GatedIn; readOnlyPositionHistory = positionHistory.AsReadOnly(); }
    private ContainerStay() { Inbound = null!; readOnlyPositionHistory = positionHistory.AsReadOnly(); } // EF Core
    public Guid Id { get; private set; }
    private Guid ContainerId { get; set; }
    public Guid LineOperatorId { get; private set; }
    public ContainerGrade Grade { get; private set; }
    public ContainerCondition Condition { get; private set; }
    public TransportInfo Inbound { get; private set; }
    public TransportInfo? Outbound { get; private set; }
    public YardPosition? CurrentPosition { get; private set; }
    public StayStatus Status { get; private set; }
    public IReadOnlyCollection<YardPosition> PositionHistory => readOnlyPositionHistory;
    public static ContainerStay GateIn(Guid lineOperatorId, ContainerGrade grade, ContainerCondition condition, TransportInfo inbound) => new(Guid.NewGuid(), lineOperatorId, grade, condition, inbound);
    public void PlaceAt(YardPosition position) { ArgumentNullException.ThrowIfNull(position); EnsureNotReleased(); if (CurrentPosition is not null) throw new DomainException(ErrorCodes.BusinessRule04, "Container is already placed."); CurrentPosition = position; positionHistory.Add(CopyPosition(position)); Status = StayStatus.InYard; }
    public void Relocate(YardPosition position) { ArgumentNullException.ThrowIfNull(position); EnsureNotReleased(); if (CurrentPosition is null) throw new DomainException(ErrorCodes.BusinessRule04, "Container has no current position."); CurrentPosition = position; positionHistory.Add(CopyPosition(position)); }
    public void Reclassify(ContainerGrade grade) { EnsureNotReleased(); Grade = grade; }
    public void ReportDamage(ContainerCondition condition) { EnsureNotReleased(); Condition = condition; }
    public void Release(Guid deliveryOrderId, TransportInfo outbound) { ArgumentNullException.ThrowIfNull(outbound); EnsureNotReleased(); if (CurrentPosition is null) throw new DomainException(ErrorCodes.BusinessRule04, "Container must be placed before release."); if (deliveryOrderId == Guid.Empty) throw new DomainException(ErrorCodes.BusinessRule07, "A delivery order is required."); Outbound = outbound; Status = StayStatus.Released; }
    private void EnsureNotReleased() { if (Status == StayStatus.Released) throw new DomainException(ErrorCodes.BusinessRule07, "Released container stay cannot be changed."); }
    private static YardPosition CopyPosition(YardPosition position) =>
        position.IsVirtual
            ? YardPosition.Virtual(position.BlockCode)
            : YardPosition.Create(position.BlockCode, position.Bay, position.Row, position.Tier);
}
