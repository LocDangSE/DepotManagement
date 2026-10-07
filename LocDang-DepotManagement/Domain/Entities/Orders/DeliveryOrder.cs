using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.ValueObjects;

namespace CleanArchitecture.Domain.Entities.Orders;

public sealed class DeliveryOrderItem
{
    private DeliveryOrderItem(Guid id, ContainerType type, ContainerSize size, int quantity) { Id = id; ContainerType = type; ContainerSize = size; Quantity = quantity; }
    private DeliveryOrderItem() { } // EF Core
    public Guid Id { get; private set; }
    public ContainerType ContainerType { get; private set; }
    public ContainerSize ContainerSize { get; private set; }
    public int Quantity { get; private set; }
    public int ReleasedQuantity { get; private set; }
    internal static DeliveryOrderItem Create(ContainerType type, ContainerSize size, int quantity) => quantity > 0 ? new(Guid.NewGuid(), type, size, quantity) : throw new DomainException(ErrorCodes.InvalidValue, "Quantity must be greater than zero.");
    internal void Increase(int quantity) { if (quantity <= 0) throw new DomainException(ErrorCodes.InvalidValue, "Quantity must be greater than zero."); Quantity += quantity; }
    internal void RegisterRelease() { if (ReleasedQuantity >= Quantity) throw new DomainException(ErrorCodes.BusinessRule07, "Delivery order quantity is exhausted."); ReleasedQuantity++; }
}

public sealed class DeliveryOrder
{
    private readonly List<DeliveryOrderItem> items = [];
    private DeliveryOrder(Guid id, Customer customer, string orderNumber, Guid lineOperatorId, DateOnly expiryDate, VesselVoyage exportVesselVoyage) { Id = id; Customer = customer; OrderNumber = orderNumber; LineOperatorId = lineOperatorId; ExpiryDate = expiryDate; ExportVesselVoyage = exportVesselVoyage; }
    private DeliveryOrder() { Customer = null!; OrderNumber = null!; ExportVesselVoyage = null!; } // EF Core
    public Guid Id { get; private set; }
    public Customer Customer { get; private set; }
    public string OrderNumber { get; private set; }
    public Guid LineOperatorId { get; private set; }
    public DateOnly ExpiryDate { get; private set; }
    public VesselVoyage ExportVesselVoyage { get; private set; }
    public IReadOnlyCollection<DeliveryOrderItem> Items => items.AsReadOnly();
    public static DeliveryOrder Create(Customer customer, string orderNumber, Guid lineOperatorId, DateOnly expiryDate, VesselVoyage voyage)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(voyage);
        if (string.IsNullOrWhiteSpace(orderNumber) || lineOperatorId == Guid.Empty) throw new DomainException(ErrorCodes.InvalidValue, "Order number and line operator are required.");
        return new DeliveryOrder(Guid.NewGuid(), customer, orderNumber.Trim(), lineOperatorId, expiryDate, voyage);
    }
    public void AddItem(ContainerType type, ContainerSize size, int quantity)
    {
        var existing = items.SingleOrDefault(item => item.ContainerType == type && item.ContainerSize == size);
        if (existing is null) items.Add(DeliveryOrderItem.Create(type, size, quantity)); else existing.Increase(quantity);
    }
    public bool IsExpired(DateOnly today) => today > ExpiryDate;
    public bool CanRelease(Container container, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(container);
        return !IsExpired(today) && items.Any(item => item.ContainerType == container.Type && item.ContainerSize == container.Size && item.ReleasedQuantity < item.Quantity);
    }
    public void RegisterRelease(Container container, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(container);
        // BR-07: an expired delivery order cannot authorize release.
        if (IsExpired(today)) throw new DomainException(ErrorCodes.BusinessRule07, "Delivery order has expired.");
        var item = items.SingleOrDefault(candidate => candidate.ContainerType == container.Type && candidate.ContainerSize == container.Size && candidate.ReleasedQuantity < candidate.Quantity) ?? throw new DomainException(ErrorCodes.BusinessRule07, "No matching quantity remains on delivery order.");
        item.RegisterRelease();
    }
}
