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
    internal static DeliveryOrderItem Create(ContainerType type, ContainerSize size, int quantity) => quantity > 0 ? new(Guid.NewGuid(), type, size, quantity) : throw new DomainException(ErrorCodes.InvalidValue, "Số lượng phải lớn hơn 0.");
    internal void Increase(int quantity) { if (quantity <= 0) throw new DomainException(ErrorCodes.InvalidValue, "Số lượng phải lớn hơn 0."); Quantity += quantity; }
    internal void RegisterRelease() { if (ReleasedQuantity >= Quantity) throw new DomainException(ErrorCodes.BusinessRule07, "Số lượng container giao không hợp lệ."); ReleasedQuantity++; }
}

public sealed class DeliveryOrder
{
    private readonly List<DeliveryOrderItem> items = [];
    private DeliveryOrder(Guid id, Customer customer, string orderNumber, Guid lineOperatorId, DateOnly expiryDate, VesselVoyage exportVesselVoyage)
    {
        Id = id; Customer = customer; OrderNumber = orderNumber; LineOperatorId = lineOperatorId; ExpiryDate = expiryDate; ExportVesselVoyage = exportVesselVoyage; Status = DeliveryOrderStatus.Active;
    }
    private DeliveryOrder() { Customer = null!; OrderNumber = null!; ExportVesselVoyage = null!; } // EF Core
    public Guid Id { get; private set; }
    public Customer Customer { get; private set; }
    public string OrderNumber { get; private set; }
    public Guid LineOperatorId { get; private set; }
    public DateOnly ExpiryDate { get; private set; }
    public VesselVoyage ExportVesselVoyage { get; private set; }
    public DeliveryOrderStatus Status { get; private set; }
    public IReadOnlyCollection<DeliveryOrderItem> Items => items.AsReadOnly();
    public static DeliveryOrder Create(Customer customer, string orderNumber, Guid lineOperatorId, DateOnly expiryDate, VesselVoyage voyage)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(voyage);
        if (string.IsNullOrWhiteSpace(orderNumber) || lineOperatorId == Guid.Empty) throw new DomainException(ErrorCodes.InvalidValue, "Số đơn hàng và hãng khai thác là bắt buộc.");
        return new DeliveryOrder(Guid.NewGuid(), customer, orderNumber.Trim(), lineOperatorId, expiryDate, voyage);
    }
    public void AddItem(ContainerType type, ContainerSize size, int quantity)
    {
        EnsureEditable();
        var existing = items.SingleOrDefault(item => item.ContainerType == type && item.ContainerSize == size);
        if (existing is null) items.Add(DeliveryOrderItem.Create(type, size, quantity)); else existing.Increase(quantity);
    }
    public void UpdateDetails(Customer customer, DateOnly expiryDate, VesselVoyage voyage, IEnumerable<(ContainerType Type, ContainerSize Size, int Quantity)> updatedItems)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(voyage);
        ArgumentNullException.ThrowIfNull(updatedItems);
        EnsureEditable();
        if (items.Any(item => item.ReleasedQuantity > 0))
            throw new DomainException(ErrorCodes.BusinessRule12, "Không thể chỉnh sửa đơn hàng đã có container được xuất bãi.");
        var replacements = updatedItems.Select(item => DeliveryOrderItem.Create(item.Type, item.Size, item.Quantity)).ToList();
        if (replacements.Count == 0)
            throw new DomainException(ErrorCodes.InvalidValue, "Lệnh giao hàng phải chứa ít nhất một mục.");
        Customer = customer;
        ExpiryDate = expiryDate;
        ExportVesselVoyage = voyage;
        items.Clear();
        items.AddRange(replacements);
    }
    public bool IsExpired(DateOnly today) => today > ExpiryDate;
    public bool CanRelease(Container container, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(container);
        return Status == DeliveryOrderStatus.Active &&
            !IsExpired(today) &&
            LineOperatorId == container.OwnerId &&
            container.OpenStay is { Status: not StayStatus.Released } &&
            items.Any(item => item.ContainerType == container.Type && item.ContainerSize == container.Size && item.ReleasedQuantity < item.Quantity);
    }
    public void RegisterRelease(Container container, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(container);
        EnsureReleasable(today);
        if (LineOperatorId != container.OwnerId || container.OpenStay is not { Status: not StayStatus.Released })
            throw new DomainException(ErrorCodes.BusinessRule07, "Lệnh giao hàng không khớp với hãng tàu hoặc lượt lưu bãi (Stay) đang hoạt động.");
        var item = items.SingleOrDefault(candidate => candidate.ContainerType == container.Type && candidate.ContainerSize == container.Size && candidate.ReleasedQuantity < candidate.Quantity) ?? throw new DomainException(ErrorCodes.BusinessRule07, "Không còn số lượng khớp trên lệnh giao hàng.");
        item.RegisterRelease();
        if (items.All(candidate => candidate.ReleasedQuantity >= candidate.Quantity)) Status = DeliveryOrderStatus.Closed;
    }

    public void Cancel()
    {
        if (Status is DeliveryOrderStatus.Closed)
            throw new DomainException(ErrorCodes.BusinessRule12, "Lệnh giao hàng đã đóng không thể hủy.");

        Status = DeliveryOrderStatus.Cancelled;
    }

    public void Reopen()
    {
        if (Status != DeliveryOrderStatus.Cancelled)
            throw new DomainException(ErrorCodes.BusinessRule12, "Chỉ lệnh giao hàng đã hủy mới có thể mở lại.");

        Status = DeliveryOrderStatus.Active;
    }

    private void EnsureEditable()
    {
        if (Status != DeliveryOrderStatus.Active)
            throw new DomainException(ErrorCodes.BusinessRule12, "Không thể chỉnh sửa lệnh giao hàng.");
    }

    private void EnsureReleasable(DateOnly today)
    {
        if (Status != DeliveryOrderStatus.Active)
            throw new DomainException(ErrorCodes.BusinessRule12, "Lệnh giao hàng không còn hoạt động.");
        if (IsExpired(today))
            throw new DomainException(ErrorCodes.BusinessRule07, "Lệnh giao hàng đã hết hạn.");
    }
}
