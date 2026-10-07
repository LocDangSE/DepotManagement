namespace CleanArchitecture.Domain.Utilities;

public static class Iso6346Calculator
{
    public static char CalculateCheckDigit(string ownerAndSerial)
    {
        if (ownerAndSerial is null || ownerAndSerial.Length != 10 || ownerAndSerial.Any(char.IsLower))
            throw new ArgumentException("ISO 6346 base must contain ten uppercase characters.", nameof(ownerAndSerial));

        int total = 0;
        for (var index = 0; index < ownerAndSerial.Length; index++)
        {
            var character = ownerAndSerial[index];
            var value = char.IsLetter(character)
                ? LetterValue(character)
                : character is >= '0' and <= '9' ? character - '0' : -1;
            if (value < 0) throw new ArgumentException("ISO 6346 base contains an invalid character.", nameof(ownerAndSerial));
            total += value * (1 << index);
        }

        var remainder = total % 11;
        return remainder == 10 ? 'X' : (char)('0' + remainder);
    }

    private static readonly int[] LetterValues =
    {
        10, 12, 13, 14, 15, 16, 17, 18, 19,
        20, 21, 23, 24, 25, 26, 27, 28, 29,
        30, 31, 32, 34, 35, 36, 37, 38
    };

    private static int LetterValue(char character)  
    {
        if (character is < 'A' or > 'Z')
            return -1;

        return LetterValues[character - 'A'];
    }
}
