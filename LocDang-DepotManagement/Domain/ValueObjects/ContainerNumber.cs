using CleanArchitecture.Domain.Utilities;

namespace CleanArchitecture.Domain.ValueObjects;

public sealed record ContainerNumber
{
    private ContainerNumber(string value)
    {
        Value = value;
        OwnerCode = value[..3];
        CategoryIdentifier = value[3];
        Serial = value.Substring(4, 6);
        CheckDigit = value[10].ToString();
    }
    public string Value { get; }
    public string OwnerCode { get; }
    public char CategoryIdentifier { get; }
    public string Serial { get; }
    public string CheckDigit { get; }
    public bool IsValid => Iso6346Calculator.CalculateCheckDigit(Value[..10]) == CheckDigit;
    public static ContainerNumber Parse(string value)
    {
        if (!TryParse(value, out var number)) throw new DomainException(ErrorCodes.InvalidContainerNumber, "Container number must be a valid ISO 6346 number.");
        return number;
    }
    public static bool TryParse(string? value, out ContainerNumber number)
    {
        number = null!;
        if (string.IsNullOrWhiteSpace(value)) return false;
        value = value.Trim().ToUpperInvariant();
        if (value.Length != 11 || value[..4].Any(character => character is < 'A' or > 'Z') || value[4..10].Any(character => character is < '0' or > '9') || ((value[10] is < '0' or > '9') && value[10] != 'X') || value[3] is not ('U' or 'J' or 'Z')) return false;
        var candidate = new ContainerNumber(value);
        if (!candidate.IsValid) return false;
        number = candidate;
        return true;
    }
    public override string ToString() => Value;
}
