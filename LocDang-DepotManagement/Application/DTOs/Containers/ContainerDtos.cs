using CleanArchitecture.Domain.Constants.Enums;

namespace LocDang_DepotManagement.Application.DTOs.Containers;

public sealed record ContainerSummaryDto(
    Guid Id,
    string ContainerNumber,
    ContainerType Type,
    string IsoCode,
    ContainerSize Size,
    decimal MaxWeightKg,
    decimal TareWeightKg,
    string OwnerCode,
    ContainerCondition Condition,
    string? CurrentPosition,
    StayStatus? Status = null,
    ContainerGrade? Grade = null);

public sealed record ContainerDetailsDto(
    Guid Id,
    string ContainerNumber,
    ContainerType Type,
    string IsoCode,
    ContainerSize Size,
    decimal MaxWeightKg,
    decimal TareWeightKg,
    DateOnly DateOfManufacture,
    Guid OwnerId,
    ContainerCondition Condition,
    LifecycleSummaryDto? Lifecycle);

public sealed record ContainerCreateRequest(
    string ContainerNumber,
    ContainerType Type,
    string IsoCode,
    ContainerSize Size,
    decimal MaxWeightKg,
    decimal TareWeightKg,
    DateOnly DateOfManufacture,
    Guid OwnerId);

public sealed record ContainerUpdateRequest(
    string IsoCode,
    ContainerType Type,
    ContainerSize Size,
    decimal MaxWeightKg,
    decimal TareWeightKg,
    DateOnly DateOfManufacture,
    Guid OwnerId);
