using CleanArchitecture.Domain.Constants.Enums;

namespace LocDang_DepotManagement.Application.DTOs.Yards;

public sealed record BlockSummaryDto(Guid Id, string Code, BlockType Type, int OddBayCount, int RowCount, int MaxTier, bool IsVirtual, int? VirtualCapacity, int TotalSlots, int OccupiedSlots);
public sealed record BlockDetailsDto(Guid Id, string Code, BlockType Type, int OddBayCount, int RowCount, int MaxTier, bool IsVirtual, int? VirtualCapacity, IReadOnlyList<YardSlotDto> Slots);
public sealed record YardSlotDto(string Position, bool IsOccupied, Guid? ContainerId, ContainerSize? OccupiedSize);
public sealed record LocationAvailabilityRequest(ContainerSize Size, string? BlockCode);
