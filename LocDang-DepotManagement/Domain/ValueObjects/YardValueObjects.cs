namespace CleanArchitecture.Domain.ValueObjects;

public sealed record YardPosition
{
    private YardPosition(string blockCode, int bay, int row, int tier, bool isVirtual = false) { BlockCode = blockCode; Bay = bay; Row = row; Tier = tier; IsVirtual = isVirtual; }
    public string BlockCode { get; }
    public int Bay { get; }
    public int Row { get; }
    public int Tier { get; }
    public bool IsVirtual { get; }
    public string Code => IsVirtual ? $"{BlockCode}-VIRTUAL" : $"{BlockCode}-{Bay:00}{Row:00}{Tier:00}";
    public static YardPosition Create(string blockCode, int bay, int row, int tier)
    {
        // BR-05: all position components are two-digit values.
        blockCode = blockCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(blockCode) || blockCode.Contains('-') || bay is < 1 or > 99 || row is < 1 or > 99 || tier is < 1 or > 99) throw new DomainException(ErrorCodes.BusinessRule06, "Các thành phần tọa độ vị trí bãi (bay, row, tier) phải từ 01 đến 99.");
        return new YardPosition(blockCode, bay, row, tier);
    }
    public static YardPosition Virtual(string blockCode)
    {
        blockCode = blockCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(blockCode)) throw new DomainException(ErrorCodes.BusinessRule06, "Mã block ảo là bắt buộc.");
        return new YardPosition(blockCode, 0, 0, 0, true);
    }
    public static YardPosition Parse(string code)
    {
        var parts = code?.Split('-', StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (parts.Length != 2 || parts[1].Length != 6 || !int.TryParse(parts[1][..2], out var bay) || !int.TryParse(parts[1].Substring(2, 2), out var row) || !int.TryParse(parts[1][4..], out var tier)) throw new DomainException(ErrorCodes.BusinessRule06, "Mã vị trí bãi phải có định dạng BLOCK-010203.");
        return Create(parts[0], bay, row, tier);
    }
    public override string ToString() => Code;
}

public sealed record BayPair
{
    private BayPair(int evenBay) { EvenBay = evenBay; FirstOddBay = evenBay * 2 - 3; SecondOddBay = evenBay * 2 - 1; }
    public int EvenBay { get; }
    public int FirstOddBay { get; }
    public int SecondOddBay { get; }
    public static BayPair FromEvenBay(int evenBay) => evenBay >= 2 && evenBay % 2 == 0 ? new BayPair(evenBay) : throw new DomainException(ErrorCodes.BusinessRule04, "Bay cho container 40ft phải là số bay chẵn dương.");
    public static BayPair FromOddBay(int oddBay) => oddBay > 0 && oddBay % 2 == 1 ? FromEvenBay((oddBay + 1) / 2) : throw new DomainException(ErrorCodes.BusinessRule04, "Số bay lẻ phải là số nguyên dương.");
}
