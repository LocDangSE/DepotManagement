using CleanArchitecture.Domain.Constants.Enums;

namespace LocDang_DepotManagement.Application.DTOs.Yards;

public sealed record BlockSummaryDto(
    Guid Id = default,
    string Code = "",
    BlockType Type = BlockType.Mixed,
    int OddBayCount = 0,
    int RowCount = 0,
    int MaxTier = 0,
    bool IsVirtual = false,
    int? VirtualCapacity = null,
    int TotalSlots = 0,
    int OccupiedSlots = 0);
public sealed record BlockDetailsDto(Guid Id, string Code, BlockType Type, int OddBayCount, int RowCount, int MaxTier, bool IsVirtual, int? VirtualCapacity, IReadOnlyList<YardSlotDto> Slots);
public sealed record YardSlotDto(
    string Position,
    bool IsOccupied,
    Guid? ContainerId,
    ContainerSize? OccupiedSize,
    bool IsReserved = false,
    Guid? ReservedForMovementId = null);
public sealed record LocationAvailabilityRequest(ContainerSize Size, string? BlockCode);
public sealed record LocationCandidateDto(string BlockCode, int Bay, int Row, int Tier, bool IsPreferred = true, string? Position = null);

public sealed record BlockContainerDto(
    Guid ContainerId,
    string ContainerNumber,
    ContainerSize Size,
    ContainerGrade? Grade,
    ContainerCondition Condition,
    DateTimeOffset? EnteredAt
);

public sealed record YardGateMetricsDto(
    int GateInToday,
    int GateOutToday
);

public sealed record YardSummaryDto(
    YardBlockMetricsDto Blocks,
    YardSlotMetricsDto Slots,
    YardContainerMetricsDto Containers,
    YardOrderMetricsDto DeliveryOrders,
    YardGateMetricsDto? GateActivity = null
);

public sealed record YardBlockMetricsDto(
    int Total,
    int Only20,
    int Only40,
    int Mixed,
    int Virtual
);

public sealed record YardSlotMetricsDto(
    int TotalSlots,
    int OccupiedSlots,
    int PhysicalTotalSlots,
    int PhysicalOccupiedSlots,
    int VirtualCapacity,
    int VirtualOccupiedSlots,
    double OccupancyRate
);

public sealed record YardContainerMetricsDto(
    int Total,
    int Feet20,
    int Feet40
);

public sealed record YardOrderMetricsDto(
    int ActiveCount,
    int ExpiringSoonCount
);

public sealed record YardPlacementRequest(
    string ContainerNumber,
    string BlockCode,
    int Bay,
    int Row,
    int Tier
);
