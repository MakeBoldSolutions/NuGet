using System.Globalization;
using System.Text;

namespace WebSpark.DataSpark;

/// <summary>Controls how <see cref="CsvLoader"/> reads CSV data and recognizes column types.</summary>
public sealed record CsvLoadOptions
{
    /// <summary>Date formats recognized by default. They all start with the year, so day and month cannot be confused.</summary>
    public static IReadOnlyList<string> DefaultDateFormats { get; } = Array.AsReadOnly(
    [
        "yyyy-MM-dd", "yyyy/MM/dd",
        "yyyy-MM-dd HH:mm", "yyyy/MM/dd HH:mm",
        "yyyy-MM-dd HH:mm:ss", "yyyy/MM/dd HH:mm:ss",
        "yyyy-MM-dd'T'HH:mmK", "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"
    ]);

    /// <summary>The name given to the loaded dataset.</summary>
    public string Name { get; init; } = "dataset";

    /// <summary>The character between values.</summary>
    public char Delimiter { get; init; } = ',';

    /// <summary>
    /// Whether to work out the delimiter from the start of the data. It can be a comma, semicolon, tab or pipe, and <see cref="Delimiter"/> is ignored.
    /// The load stops with a <see cref="CsvFormatException"/> when more than one fits, or none does.
    /// </summary>
    public bool DetectDelimiter { get; init; }

    /// <summary>Whether the first record holds column names. When false, columns are named "Column 1", "Column 2" and so on.</summary>
    public bool HasHeader { get; init; } = true;

    /// <summary>The most data rows to load, or null for no limit. <see cref="Dataset.IsTruncated"/> reports whether rows were left out.</summary>
    public int? MaxRows { get; init; }

    /// <summary>
    /// Whether rows may have fewer values than there are columns. The missing values are then blank.
    /// When false, such a row stops the load with a <see cref="CsvFormatException"/>. Rows with extra values always do.
    /// </summary>
    public bool AllowShortRows { get; init; }

    /// <summary>Text to treat as blank, such as "NA" or "?". Case is ignored. Empty and whitespace values are always blank.</summary>
    public IReadOnlyCollection<string> MissingValues { get; init; } = [];

    /// <summary>The culture used to read numbers and dates.</summary>
    public CultureInfo Culture { get; init; } = CultureInfo.InvariantCulture;

    /// <summary>The number styles to accept. Add <see cref="NumberStyles.AllowThousands"/> for values such as "1,234".</summary>
    public NumberStyles NumberStyles { get; init; } = NumberStyles.Float;

    /// <summary>The exact date formats to recognize. Values with a UTC offset are converted to UTC.</summary>
    public IReadOnlyList<string> DateFormats { get; init; } = DefaultDateFormats;

    /// <summary>
    /// The encoding used to read streams, or null for UTF-8. A byte order mark takes precedence.
    /// With null, bytes that are not valid UTF-8 stop the load instead of being replaced.
    /// </summary>
    public Encoding? Encoding { get; init; }
}
