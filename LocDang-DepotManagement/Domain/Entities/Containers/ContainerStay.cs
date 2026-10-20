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
    public void PlaceAt(YardPosition position) { ArgumentNullException.ThrowIfNull(position); EnsureNotReleased(); if (CurrentPosition is not null) throw new DomainException(ErrorCodes.BusinessRule04, "Container đã được đặt vị trí."); CurrentPosition = position; positionHistory.Add(CopyPosition(position)); Status = StayStatus.InYard; }
    public void Relocate(YardPosition position) { ArgumentNullException.ThrowIfNull(position); EnsureNotReleased(); if (CurrentPosition is null) throw new DomainException(ErrorCodes.BusinessRule04, "Container chưa có vị trí hiện tại trong bãi."); CurrentPosition = position; positionHistory.Add(CopyPosition(position)); }
    public void Reclassify(ContainerGrade grade) { EnsureNotReleased(); Grade = grade; }
    public void ReportDamage(ContainerCondition condition) { EnsureNotReleased(); Condition = condition; }
    public void Release(Guid deliveryOrderId, TransportInfo outbound) { ArgumentNullException.ThrowIfNull(outbound); EnsureNotReleased(); if (CurrentPosition is null) throw new DomainException(ErrorCodes.BusinessRule04, "Container phải được xếp vị trí trước khi rời bãi."); if (deliveryOrderId == Guid.Empty) throw new DomainException(ErrorCodes.BusinessRule07, "Lệnh giao hàng (Delivery Order) là bắt buộc."); Outbound = outbound; Status = StayStatus.Released; }
    private void EnsureNotReleased() { if (Status == StayStatus.Released) throw new DomainException(ErrorCodes.BusinessRule07, "Không thể thay đổi thông tin container đã rời bãi."); }
    private static YardPosition CopyPosition(YardPosition position) =>
        position.IsVirtual
            ? YardPosition.Virtual(position.BlockCode)
            : YardPosition.Create(position.BlockCode, position.Bay, position.Row, position.Tier);
}
