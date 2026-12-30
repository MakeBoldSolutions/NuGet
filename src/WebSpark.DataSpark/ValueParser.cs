using System.Globalization;

namespace WebSpark.DataSpark;

/// <summary>Reads numbers and dates without guessing at identifiers or ambiguous dates.</summary>
internal sealed class ValueParser(CultureInfo culture, NumberStyles numberStyles, IReadOnlyList<string> dateFormats)
{
    // A double keeps every whole number of up to 15 digits exactly.
    private const int MaxExactDigits = 15;
    private readonly string[] formats = [.. dateFormats];

    public static ValueParser Default { get; } = new(CultureInfo.InvariantCulture, NumberStyles.Float, CsvLoadOptions.DefaultDateFormats);

    public bool TryNumber(string value, out double number)
    {
        number = 0;
        return !IsIdentifier(value) && double.TryParse(value, numberStyles, culture, out number) && double.IsFinite(number);
    }

    public bool TryDate(string value, out DateTime date) =>
        DateTime.TryParseExact(value.AsSpan().Trim(), formats, culture, DateTimeStyles.AdjustToUniversal, out date);

    // Codes such as "00501" and 16-digit account numbers would change if they were read as numbers.
    private static bool IsIdentifier(string value)
    {
        var digits = value.AsSpan().Trim().TrimStart("+-");
        if (digits.Length > 1 && digits[0] == '0' && char.IsAsciiDigit(digits[1])) return true;
        return digits.Length > MaxExactDigits && !digits.ContainsAnyExceptInRange('0', '9');
    }
}
