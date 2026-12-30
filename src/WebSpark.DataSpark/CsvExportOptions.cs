using System.Globalization;
using System.Text;

namespace WebSpark.DataSpark;

/// <summary>Controls how a dataset or pivot table is written as CSV.</summary>
public sealed record CsvExportOptions
{
    /// <summary>The character between values. Excel expects a semicolon in countries that use a decimal comma.</summary>
    public char Delimiter { get; init; } = ',';

    /// <summary>
    /// Whether to put an apostrophe before text that a spreadsheet could run as a formula, such as text that starts with =, +, - or @. Numbers such as -5 do not change.
    /// Turn it off only when another program reads the file and needs the exact values.
    /// </summary>
    public bool ProtectFormulas { get; init; } = true;

    /// <summary>Whether a pivot table includes its totals. A dataset has none.</summary>
    public bool IncludeTotals { get; init; } = true;
}

/// <summary>Writes records as CSV.</summary>
internal static class CsvExport
{
    private const string LineEnd = "\r\n";

    public static string ToText(IEnumerable<IReadOnlyList<string>> records, CsvExportOptions? options)
    {
        options = Check(options);
        var text = new StringBuilder();
        foreach (var record in records) text.Append(ToLine(record, options));
        return text.ToString();
    }

    public static async Task WriteAsync(TextWriter writer, IEnumerable<IReadOnlyList<string>> records, CsvExportOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(writer);
        options = Check(options);
        foreach (var record in records) await writer.WriteAsync(ToLine(record, options).AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static CsvExportOptions Check(CsvExportOptions? options) =>
        options?.Delimiter is '"' or '\r' or '\n' ? throw new ArgumentException("The delimiter cannot be a quote or a line break.", nameof(options)) : options ?? new();

    private static string ToLine(IReadOnlyList<string> record, CsvExportOptions options)
    {
        // A line with nothing on it would be skipped when the file is read again.
        if (record is [""]) return "\"\"" + LineEnd;
        return string.Join(options.Delimiter, record.Select(value => Quote(options.ProtectFormulas && IsFormula(value) ? "'" + value : value, options.Delimiter))) + LineEnd;
    }

    // Common delimiters are always quoted, so the file still reads well when a program expects a different one.
    private static string Quote(string value, char delimiter) =>
        value.Contains(delimiter) || value.AsSpan().ContainsAny("\",;\t|\r\n") || (value.Length > 0 && (char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1])))
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;

    private static bool IsFormula(string value)
    {
        // Spaces and invisible characters can hide the first character that counts.
        var start = 0;
        while (start < value.Length && (char.IsWhiteSpace(value[start]) || char.IsControl(value[start]) || char.GetUnicodeCategory(value[start]) == UnicodeCategory.Format)) start++;
        if (start == value.Length) return false;
        // The last four are the full-width forms, which some spreadsheets treat the same way.
        return value[start] switch
        {
            '=' or '@' or '\uFF1D' or '\uFF20' or '\uFF0B' or '\uFF0D' => true,
            '+' or '-' => !IsNumber(value.AsSpan(start + 1)),
            _ => false
        };
    }

    // Accepts any decimal and thousands separators, because the text may be in the format of another country.
    private static bool IsNumber(ReadOnlySpan<char> text)
    {
        text = text.TrimEnd();
        if (text.Length == 0 || !(char.IsAsciiDigit(text[0]) || text[0] is '.' or ',')) return false;
        var hasExponent = false;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (char.IsAsciiDigit(character)) continue;
            if (!hasExponent && character is '.' or ',' or '\u00A0' or '\u202F' or '\'') continue;
            if (hasExponent || character is not ('e' or 'E')) return false;
            hasExponent = true;
            if (index + 1 < text.Length && text[index + 1] is '+' or '-') index++;
        }
        return true;
    }
}
