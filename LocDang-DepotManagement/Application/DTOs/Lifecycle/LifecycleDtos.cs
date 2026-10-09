using CleanArchitecture.Domain.Constants.Enums;

namespace LocDang_DepotManagement.Application.DTOs.Containers;

public sealed record GateInRequest(
    string ContainerNumber,
    Guid LineOperatorId,
    ContainerGrade Grade,
    ContainerCondition Condition,
    TransportInfoDto Inbound,
    Guid? BlockId,
    int? Bay,
    int? Row,
    int? Tier);

public sealed record GateOutRequest(
    string ContainerNumber,
    Guid DeliveryOrderId,
    TransportInfoDto Outbound);

public sealed record TransportInfoDto(TransportKind Kind, string Reference, DateTimeOffset OccurredOn);
public sealed record LifecycleSummaryDto(
    string ContainerNumber,
    ContainerGrade Grade,
    ContainerCondition Condition,
    string? CurrentPosition,
    bool HasOpenStay,
    DeliveryOrderStatus? DeliveryOrderStatus);

public sealed record ConditionUpdateRequest(ContainerCondition Condition);
public sealed record GradeUpdateRequest(ContainerGrade Grade);
public sealed record MoveRequest(string BlockCode, int Bay, int Row, int Tier);
