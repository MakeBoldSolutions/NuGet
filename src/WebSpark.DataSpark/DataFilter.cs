using System.Text.Json.Serialization;

namespace WebSpark.DataSpark;

/// <summary>How a <see cref="DataFilter"/> chooses rows.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DataFilterKind>))]
public enum DataFilterKind
{
    /// <summary>Keeps rows whose value is in <see cref="DataFilter.Values"/>.</summary>
    Include,
    /// <summary>Drops rows whose value is in <see cref="DataFilter.Values"/>.</summary>
    Exclude,
    /// <summary>Keeps rows whose number is from <see cref="DataFilter.Minimum"/> to <see cref="DataFilter.Maximum"/>.</summary>
    Range,
    /// <summary>Keeps rows whose value contains any of the text in <see cref="DataFilter.Values"/>, ignoring case.</summary>
    Contains,
    /// <summary>Keeps rows whose date is from <see cref="DataFilter.From"/> to <see cref="DataFilter.To"/>, including both days.</summary>
    DateRange
}

/// <summary>Chooses rows by the value in one column. Filters can be saved as JSON.</summary>
public sealed record DataFilter
{
    /// <summary>The column to test.</summary>
    public required string Column { get; init; }

    /// <summary>How to choose rows.</summary>
    public DataFilterKind Kind { get; init; }

    /// <summary>The exact values to include or exclude, or the text to look for. Use an empty string to include or exclude blank values.</summary>
    public IReadOnlyList<string> Values { get; init; } = [];

    /// <summary>The lowest number to keep, or null for no lower limit.</summary>
    public double? Minimum { get; init; }

    /// <summary>The highest number to keep, or null for no upper limit.</summary>
    public double? Maximum { get; init; }

    /// <summary>The first day to keep, or null for no first day.</summary>
    public DateOnly? From { get; init; }

    /// <summary>The last day to keep, or null for no last day. All times on this day are kept.</summary>
    public DateOnly? To { get; init; }

    /// <summary>Keeps rows that have one of these values.</summary>
    /// <param name="column">The column to test.</param>
    /// <param name="values">The exact values to keep.</param>
    /// <returns>The filter.</returns>
    public static DataFilter Include(string column, params IEnumerable<string> values) =>
        new() { Column = column, Kind = DataFilterKind.Include, Values = [.. values] };

    /// <summary>Drops rows that have one of these values.</summary>
    /// <param name="column">The column to test.</param>
    /// <param name="values">The exact values to drop.</param>
    /// <returns>The filter.</returns>
    public static DataFilter Exclude(string column, params IEnumerable<string> values) =>
        new() { Column = column, Kind = DataFilterKind.Exclude, Values = [.. values] };

    /// <summary>Keeps rows with a number in a range, including both ends. Blank values are dropped.</summary>
    /// <param name="column">The number column to test.</param>
    /// <param name="minimum">The lowest number to keep, or null for no lower limit.</param>
    /// <param name="maximum">The highest number to keep, or null for no upper limit.</param>
    /// <returns>The filter.</returns>
    public static DataFilter Range(string column, double? minimum, double? maximum) =>
        new() { Column = column, Kind = DataFilterKind.Range, Minimum = minimum, Maximum = maximum };

    /// <summary>Keeps rows whose value contains any of these pieces of text, ignoring case.</summary>
    /// <param name="column">The column to test.</param>
    /// <param name="text">The text to look for.</param>
    /// <returns>The filter.</returns>
    public static DataFilter Contains(string column, params IEnumerable<string> text) =>
        new() { Column = column, Kind = DataFilterKind.Contains, Values = [.. text] };

    /// <summary>Keeps rows with a date in a range, including all of the first and the last day. Blank values are dropped.</summary>
    /// <param name="column">The date column to test.</param>
    /// <param name="from">The first day to keep, or null for no first day.</param>
    /// <param name="to">The last day to keep, or null for no last day.</param>
    /// <returns>The filter.</returns>
    public static DataFilter DateRange(string column, DateOnly? from, DateOnly? to) =>
        new() { Column = column, Kind = DataFilterKind.DateRange, From = from, To = to };

    internal Func<int, bool> CreateTest(Dataset dataset)
    {
        var column = dataset[Column];
        if (Kind == DataFilterKind.Range)
        {
            if (Minimum is null && Maximum is null) throw new ArgumentException($"The range filter on '{Column}' needs a minimum or a maximum.");
            if (column.Kind is not (DataKind.Number or DataKind.Empty)) throw new ArgumentException($"The range filter needs a number column, but '{Column}' is {column.Kind}.");
            return row => column.GetNumber(row) is { } number && !(number < Minimum) && !(number > Maximum);
        }
        if (Kind == DataFilterKind.DateRange)
        {
            if (From is null && To is null) throw new ArgumentException($"The date range filter on '{Column}' needs a first or a last day.");
            if (column.Kind is not (DataKind.Date or DataKind.Empty)) throw new ArgumentException($"The date range filter needs a date column, but '{Column}' is {column.Kind}.");
            return row => column.GetDate(row) is { } date && !(DateOnly.FromDateTime(date) < From) && !(DateOnly.FromDateTime(date) > To);
        }
        if (Kind == DataFilterKind.Contains)
        {
            string[] text = [.. Values ?? []];
            if (text.Length == 0 || Array.Exists(text, string.IsNullOrEmpty)) throw new ArgumentException($"The contains filter on '{Column}' needs text to look for.");
            return row => Array.Exists(text, part => column.Values[row].Contains(part, StringComparison.OrdinalIgnoreCase));
        }
        if (Kind is not (DataFilterKind.Include or DataFilterKind.Exclude)) throw new ArgumentException($"The filter on '{Column}' has an unknown kind.");
        var values = new HashSet<string>(Values ?? [], StringComparer.Ordinal);
        var keep = Kind == DataFilterKind.Include;
        return row => values.Contains(column.Values[row]) == keep;
    }
}
