using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.ValueObjects;

namespace CleanArchitecture.Domain.Entities.Containers;

public sealed class Container
{
    private Container(Guid id, ContainerNumber number, ContainerType type, IsoCode isoCode, ContainerSize size, Weight maxWeight, Weight tareWeight, DateOnly manufactureDate, Guid ownerId, ContainerCondition condition) { Id = id; Number = number; Type = type; IsoCode = isoCode; Size = size; MaxWeight = maxWeight; TareWeight = tareWeight; DateOfManufacture = manufactureDate; OwnerId = ownerId; Condition = condition; }
    private Container() { Number = null!; IsoCode = null!; MaxWeight = null!; TareWeight = null!; } // EF Core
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
    public ContainerStay? OpenStay { get; private set; }
    public static Container Create(ContainerNumber number, ContainerType type, IsoCode isoCode, ContainerSize size, Weight maxWeight, Weight tareWeight, DateOnly manufactureDate, Guid ownerId, ContainerCondition condition = ContainerCondition.Normal)
    {
        ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(isoCode);
        ArgumentNullException.ThrowIfNull(maxWeight);
        ArgumentNullException.ThrowIfNull(tareWeight);
        if (ownerId == Guid.Empty) throw new DomainException(ErrorCodes.InvalidValue, "Container owner is required.");
        if (manufactureDate > DateOnly.FromDateTime(DateTime.UtcNow)) throw new DomainException(ErrorCodes.InvalidValue, "Manufacture date cannot be in the future.");
        if (tareWeight.Kilograms >= maxWeight.Kilograms) throw new DomainException(ErrorCodes.InvalidValue, "Tare weight must be less than maximum weight.");
        return new Container(Guid.NewGuid(), number, type, isoCode, size, maxWeight, tareWeight, manufactureDate, ownerId, condition);
    }
    public void GateIn(Guid lineOperatorId, ContainerGrade grade, ContainerCondition condition, TransportInfo inbound)
    {
        ArgumentNullException.ThrowIfNull(inbound);
        if (lineOperatorId == Guid.Empty) throw new DomainException(ErrorCodes.InvalidValue, "Line operator is required.");
        // BR-07: one container cannot have two open stays.
        if (OpenStay is not null && OpenStay.Status != StayStatus.Released) throw new DomainException(ErrorCodes.BusinessRule07, "Container already has an open stay.");
        OpenStay = ContainerStay.GateIn(lineOperatorId, grade, condition, inbound); Condition = condition;
    }
    public void PlaceAt(YardPosition position) => RequireStay().PlaceAt(position);
    public void Relocate(YardPosition position) => RequireStay().Relocate(position);
    public void Reclassify(ContainerGrade grade) => RequireStay().Reclassify(grade);
    public void ReportDamage(ContainerCondition condition) { RequireStay().ReportDamage(condition); Condition = condition; }
    public void Release(Guid deliveryOrderId, TransportInfo outbound) { ArgumentNullException.ThrowIfNull(outbound); RequireStay().Release(deliveryOrderId, outbound); }
    private ContainerStay RequireStay() => OpenStay ?? throw new DomainException(ErrorCodes.BusinessRule07, "Container has no open stay.");
}
