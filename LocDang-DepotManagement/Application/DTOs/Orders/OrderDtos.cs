using CleanArchitecture.Domain.Constants.Enums;

namespace LocDang_DepotManagement.Application.DTOs.Orders;

public sealed record DeliveryOrderCreateRequest(
    string OrderNumber,
    Guid LineOperatorId,
    string CustomerTaxCode,
    string CustomerName,
    DateOnly ExpiryDate,
    string Vessel,
    string Voyage,
    IReadOnlyList<DeliveryOrderItemRequest> Items);

public sealed record DeliveryOrderUpdateRequest(
    string CustomerTaxCode,
    string CustomerName,
    DateOnly ExpiryDate,
    string Vessel,
    string Voyage,
    IReadOnlyList<DeliveryOrderItemRequest> Items);

public sealed record DeliveryOrderItemRequest(ContainerType ContainerType, ContainerSize ContainerSize, int Quantity);

public sealed record DeliveryOrderSummaryDto(
    Guid Id,
    string OrderNumber,
    Guid LineOperatorId,
    string CustomerTaxCode,
    string CustomerName,
    DateOnly ExpiryDate,
    string Vessel,
    string Voyage,
    DeliveryOrderStatus Status,
    int TotalQuantity,
    int ReleasedQuantity);

public sealed record DeliveryOrderDetailsDto(
    Guid Id,
    string OrderNumber,
    Guid LineOperatorId,
    string CustomerTaxCode,
    string CustomerName,
    DateOnly ExpiryDate,
    string Vessel,
    string Voyage,
    DeliveryOrderStatus Status,
    IReadOnlyList<DeliveryOrderItemDto> Items);

public sealed record DeliveryOrderItemDto(ContainerType ContainerType, ContainerSize ContainerSize, int Quantity, int ReleasedQuantity);
