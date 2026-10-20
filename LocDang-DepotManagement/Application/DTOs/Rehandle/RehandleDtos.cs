using CleanArchitecture.Domain.Constants.Enums;
using LocDang_DepotManagement.Application.DTOs.Movements;

namespace LocDang_DepotManagement.Application.DTOs.Rehandle;

public sealed record RehandleTargetDto(
    Guid ContainerId,
    string ContainerNumber,
    string? LineOperatorCode,
    string? LineOperatorName,
    ContainerType Type,
    ContainerSize Size,
    ContainerCondition Condition,
    ContainerGrade? Grade,
    string? Position,
    string? BlockCode,
    int? Bay,
    int? Row,
    int? Tier,
    bool IsVirtual);

public sealed record RehandleBlockerDto(
    Guid ContainerId,
    string ContainerNumber,
    ContainerSize Size,
    ContainerCondition Condition,
    ContainerGrade? Grade,
    string Position,
    string Status,
    bool IsMovable);

public sealed record RehandleColumnSlotDto(
    int Tier,
    string Position,
    bool IsOccupied,
    Guid? ContainerId,
    string? ContainerNumber,
    ContainerSize? Size,
    string Status,
    int? Bay = null); // "target" | "blocking" | "normal" | "empty"

public sealed record RehandleDeliveryOrderDto(
    Guid Id,
    string OrderNumber,
    string CustomerName,
    string CustomerTaxCode,
    string? LineOperatorCode,
    string? LineOperatorName,
    DeliveryOrderStatus Status,
    DateOnly ExpiryDate,
    int TotalQuantity,
    int ReleasedQuantity);

public sealed record RehandleCandidateDto(
    Guid ContainerId,
    string ContainerNumber,
    ContainerType Type,
    ContainerSize Size,
    ContainerGrade? Grade,
    string? Position,
    int BlockingCount,
    bool IsImmediatelyReady);

public sealed record RehandleContextDto(
    RehandleTargetDto? Target,
    IReadOnlyList<RehandleBlockerDto> Blockers,
    IReadOnlyList<RehandleColumnSlotDto> Column,
    RehandleDeliveryOrderDto? DeliveryOrder,
    IReadOnlyList<RehandleCandidateDto> Candidates,
    IReadOnlyList<RelocationPlanStepDto> RelocationSuggestions,
    IReadOnlyList<RelocationOptionDto>? TargetSuggestions = null);

