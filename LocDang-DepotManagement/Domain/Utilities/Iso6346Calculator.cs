namespace CleanArchitecture.Domain.Utilities;

public static class Iso6346Calculator
{
    public static string CalculateCheckDigit(string ownerAndSerial)
    {
        if (ownerAndSerial is null || ownerAndSerial.Length != 10 || ownerAndSerial.Any(char.IsLower))
            throw new ArgumentException("ISO 6346 base must contain ten uppercase characters.", nameof(ownerAndSerial));

        int total = 0;
        for (var index = 0; index < ownerAndSerial.Length; index++)
        {
            var character = ownerAndSerial[index];
            var value = char.IsLetter(character) ? LetterValue(character) : character - '0';
            if (value < 0) throw new ArgumentException("ISO 6346 base contains an invalid character.", nameof(ownerAndSerial));
            total += value * (1 << index);
        }

        var remainder = total % 11;
        return remainder == 10 ? "X" : remainder.ToString();
    }

    private static int LetterValue(char character)
    {
        if (character is < 'A' or > 'Z') return -1;
        var value = character - 'A' + 10;
        if (value % 11 == 0) value++;
        return value;
    }
}
