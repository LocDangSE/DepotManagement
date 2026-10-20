using CleanArchitecture.Domain.Constants.Enums;

namespace CleanArchitecture.Domain.ValueObjects;

public sealed record IsoCode
{
    private IsoCode(string value) => Value = value;
    public string Value { get; }
    public static IsoCode Create(string value)
    {
        value = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (value.Length != 4 || value[0] is < '0' or > '9' || value[1] is < '0' or > '9' || value[2] is < 'A' or > 'Z' || value[3] is < '0' or > '9') throw new DomainException(ErrorCodes.InvalidValue, "Mã ISO phải có định dạng 00A0.");
        return new IsoCode(value);
    }
    public override string ToString() => Value;
}

public sealed record Weight
{
    private Weight(decimal kilograms) => Kilograms = kilograms;
    public decimal Kilograms { get; }
    public static Weight Create(decimal kilograms) => kilograms > 0 ? new Weight(kilograms) : throw new DomainException(ErrorCodes.InvalidValue, "Trọng lượng phải lớn hơn 0.");
}

public sealed record TransportInfo
{
    private TransportInfo(TransportKind kind, string reference, DateTimeOffset occurredOn) { Kind = kind; Reference = reference; OccurredOn = occurredOn; }
    public TransportKind Kind { get; }
    public string Reference { get; }
    public DateTimeOffset OccurredOn { get; }
    public static TransportInfo Create(TransportKind kind, string reference, DateTimeOffset occurredOn) => string.IsNullOrWhiteSpace(reference) ? throw new DomainException(ErrorCodes.InvalidValue, "Thông tin phương tiện vận chuyển là bắt buộc.") : new TransportInfo(kind, reference.Trim(), occurredOn);
}
