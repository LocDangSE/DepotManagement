namespace CleanArchitecture.Domain.ValueObjects;

public sealed record Customer
{
    private Customer(string taxCode, string name) { TaxCode = taxCode; Name = name; }
    public string TaxCode { get; }
    public string Name { get; }
    public static Customer Create(string taxCode, string name) => string.IsNullOrWhiteSpace(taxCode) || string.IsNullOrWhiteSpace(name) ? throw new DomainException(ErrorCodes.InvalidValue, "Mã số thuế và tên khách hàng là bắt buộc.") : new Customer(taxCode.Trim(), name.Trim());
}

public sealed record VesselVoyage
{
    private VesselVoyage(string vessel, string voyage) { Vessel = vessel; Voyage = voyage; }
    public string Vessel { get; }
    public string Voyage { get; }
    public static VesselVoyage Create(string vessel, string voyage) => string.IsNullOrWhiteSpace(vessel) || string.IsNullOrWhiteSpace(voyage) ? throw new DomainException(ErrorCodes.InvalidValue, "Tên tàu và số chuyến là bắt buộc.") : new VesselVoyage(vessel.Trim(), voyage.Trim());
}
