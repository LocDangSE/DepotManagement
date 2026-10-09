using CleanArchitecture.Domain.Constants.Enums;

namespace LocDang_DepotManagement.Application.DTOs.Movements;

public sealed record RelocationRequest(
    string ContainerNumber,
    string FromBlockCode,
    int FromBay,
    int FromRow,
    int FromTier,
    string ToBlockCode,
    int ToBay,
    int ToRow,
    int ToTier);

public sealed record RelocationOptionDto(string BlockCode, int Bay, int Row, int Tier, bool IsPreferred);

public sealed record BlockingContainerDto(Guid ContainerId, string ContainerNumber, string Position, ContainerSize Size);

public sealed record RelocationPlanStepDto(
    Guid ContainerId,
    string ContainerNumber,
    string FromPosition,
    IReadOnlyList<RelocationOptionDto> Options);

public sealed record RetrievalPlanDto(
    string ContainerNumber,
    string? CurrentPosition,
    IReadOnlyList<BlockingContainerDto> BlockingContainers,
    IReadOnlyList<RelocationPlanStepDto> RelocationSteps);

public sealed record MovementDto(
    Guid Id,
    Guid ContainerId,
    MovementStatus Status,
    string SourcePosition,
    string TargetPosition,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);
