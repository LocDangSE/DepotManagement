using System.Collections.ObjectModel;
using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.ValueObjects;

namespace CleanArchitecture.Domain.Entities.Containers;

public sealed class Container
{
    private readonly List<ContainerStay> stays = [];
    private readonly ReadOnlyCollection<ContainerStay> readOnlyStays;
    private Container(Guid id, ContainerNumber number, ContainerType type, IsoCode isoCode, ContainerSize size, Weight maxWeight, Weight tareWeight, DateOnly manufactureDate, Guid ownerId, ContainerCondition condition) { Id = id; Number = number; Type = type; IsoCode = isoCode; Size = size; MaxWeight = maxWeight; TareWeight = tareWeight; DateOfManufacture = manufactureDate; OwnerId = ownerId; Condition = condition; readOnlyStays = stays.AsReadOnly(); }
    private Container() { Number = null!; IsoCode = null!; MaxWeight = null!; TareWeight = null!; readOnlyStays = stays.AsReadOnly(); } // EF Core
    public Guid Id { get; private set; }
    public ContainerNumber Number { get; private set; }
    public ContainerType Type { get; private set; }
    public IsoCode IsoCode { get; private set; }
    public ContainerSize Size { get; private set; }
    public Weight MaxWeight { get; private set; }
    public Weight TareWeight { get; private set; }
    public DateOnly DateOfManufacture { get; private set; }
    public Guid OwnerId { get; private set; }
    public ContainerCondition Condition { get; private set; }
    public IReadOnlyCollection<ContainerStay> Stays => readOnlyStays;
    public ContainerStay? OpenStay =>
        stays.FirstOrDefault(stay => stay.Status != StayStatus.Released) ??
        stays.OrderByDescending(stay => stay.Inbound.OccurredOn).FirstOrDefault();
    public static Container Create(ContainerNumber number, ContainerType type, IsoCode isoCode, ContainerSize size, Weight maxWeight, Weight tareWeight, DateOnly manufactureDate, Guid ownerId, ContainerCondition condition = ContainerCondition.Normal)
    {
        ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(isoCode);
        ArgumentNullException.ThrowIfNull(maxWeight);
        ArgumentNullException.ThrowIfNull(tareWeight);
        if (ownerId == Guid.Empty) throw new DomainException(ErrorCodes.InvalidValue, "Chủ sở hữu container là bắt buộc.");
        if (manufactureDate > DateOnly.FromDateTime(DateTime.UtcNow)) throw new DomainException(ErrorCodes.InvalidValue, "Ngày sản xuất không thể ở tương lai.");
        if (tareWeight.Kilograms >= maxWeight.Kilograms) throw new DomainException(ErrorCodes.InvalidValue, "Trọng lượng tịnh phải nhỏ hơn trọng lượng tối đa.");
        return new Container(Guid.NewGuid(), number, type, isoCode, size, maxWeight, tareWeight, manufactureDate, ownerId, condition);
    }
    public void UpdateDetails(ContainerType type, IsoCode isoCode, ContainerSize size, Weight maxWeight, Weight tareWeight, DateOnly manufactureDate, Guid ownerId)
    {
        ArgumentNullException.ThrowIfNull(isoCode);
        ArgumentNullException.ThrowIfNull(maxWeight);
        ArgumentNullException.ThrowIfNull(tareWeight);
        if (ownerId == Guid.Empty) throw new DomainException(ErrorCodes.InvalidValue, "Chủ sở hữu container là bắt buộc.");
        if (manufactureDate > DateOnly.FromDateTime(DateTime.UtcNow)) throw new DomainException(ErrorCodes.InvalidValue, "Ngày sản xuất không thể ở tương lai.");
        if (tareWeight.Kilograms >= maxWeight.Kilograms) throw new DomainException(ErrorCodes.InvalidValue, "Trọng lượng vỏ phải nhỏ hơn trọng lượng tối đa.");
        if (OpenStay is { Status: not StayStatus.Released })
            throw new DomainException(ErrorCodes.BusinessRule12, "Không thể thay đổi thông tin chi tiết container khi đang lưu bãi.");
        Type = type;
        IsoCode = isoCode;
        Size = size;
        MaxWeight = maxWeight;
        TareWeight = tareWeight;
        DateOfManufacture = manufactureDate;
        OwnerId = ownerId;
    }
    public void GateIn(Guid lineOperatorId, ContainerGrade grade, ContainerCondition condition, TransportInfo inbound)
    {
        ArgumentNullException.ThrowIfNull(inbound);
        if (lineOperatorId == Guid.Empty) throw new DomainException(ErrorCodes.InvalidValue, "Hãng khai thác (Line Operator) là bắt buộc.");
        // BR-12: one container cannot have two open stays.
        if (stays.Any(stay => stay.Status != StayStatus.Released)) throw new DomainException(ErrorCodes.BusinessRule12, "Container đã có một lượt lưu bãi (Stay) đang hoạt động.");
        stays.Add(ContainerStay.GateIn(lineOperatorId, grade, condition, inbound));
        Condition = condition;
    }
    public void PlaceAt(YardPosition position) => RequireStay().PlaceAt(position);
    public void Relocate(YardPosition position) => RequireStay().Relocate(position);
    public void Reclassify(ContainerGrade grade) => RequireStay().Reclassify(grade);
    public void ReportDamage(ContainerCondition condition) { RequireStay().ReportDamage(condition); Condition = condition; }
    public void Release(Guid deliveryOrderId, TransportInfo outbound) { ArgumentNullException.ThrowIfNull(outbound); RequireStay().Release(deliveryOrderId, outbound); }
    private ContainerStay RequireStay() => OpenStay ?? throw new DomainException(ErrorCodes.BusinessRule07, "Container chưa có lượt lưu bãi (Stay).");
}
