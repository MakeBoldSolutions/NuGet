using System.Globalization;
using System.Text.Json.Serialization;

namespace WebSpark.DataSpark;

/// <summary>The part of a date to group by.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DatePart>))]
public enum DatePart
{
    /// <summary>The year, such as "2025".</summary>
    Year,
    /// <summary>The quarter of a year, such as "2025-Q1".</summary>
    Quarter,
    /// <summary>The month of a year, such as "2025-01".</summary>
    Month,
    /// <summary>The day, such as "2025-01-31". Use it to ignore the time.</summary>
    Day,
    /// <summary>The month in any year, such as "January". Use it next to <see cref="Year"/> to compare years.</summary>
    MonthOfYear,
    /// <summary>The day of the week, such as "Monday". Weeks start on Monday.</summary>
    Weekday
}

/// <summary>
/// Puts the dates or numbers of a column in groups, for the rows or columns of a pivot table. Set either <see cref="DatePart"/> or <see cref="Width"/>.
/// Blank values stay in a group of their own, and groups without rows are left out. Groupings can be saved as JSON.
/// </summary>
public sealed record PivotGrouping
{
    /// <summary>The date or number column to group.</summary>
    public required string Column { get; init; }

    /// <summary>
    /// The name to use in <see cref="PivotDefinition.Rows"/> or <see cref="PivotDefinition.Columns"/>, or null to use the name of the column.
    /// Give each grouping a name to group one column in more than one way.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>The part of the date to group by, or null for number ranges.</summary>
    public DatePart? DatePart { get; init; }

    /// <summary>The size of each number range, or null for dates.</summary>
    public double? Width { get; init; }

    /// <summary>A number where a range starts. The other ranges follow from it in both directions.</summary>
    public double Start { get; init; }

    /// <summary>Groups dates.</summary>
    /// <param name="column">The date column.</param>
    /// <param name="datePart">The part of the date to group by.</param>
    /// <param name="name">The name to use in the pivot definition, or null to use the name of the column.</param>
    /// <returns>The grouping.</returns>
    public static PivotGrouping ByDate(string column, DatePart datePart, string? name = null) =>
        new() { Column = column, DatePart = datePart, Name = name };

    /// <summary>Groups numbers in ranges of the same size. A range includes its start, and its end belongs to the next range.</summary>
    /// <param name="column">The number column.</param>
    /// <param name="width">The size of each range.</param>
    /// <param name="start">A number where a range starts.</param>
    /// <param name="name">The name to use in the pivot definition, or null to use the name of the column.</param>
    /// <returns>The grouping.</returns>
    public static PivotGrouping ByRange(string column, double width, double start = 0, string? name = null) =>
        new() { Column = column, Width = width, Start = start, Name = name };

    internal string KeyName => string.IsNullOrEmpty(Name) ? Column : Name;

    /// <summary>Checks the grouping against the unfiltered data, so its labels do not change with the filters.</summary>
    internal Func<DatasetColumn, PivotKeyColumn> Prepare(Dataset source)
    {
        var column = source[Column];
        if (!string.Equals(KeyName, column.Name, StringComparison.OrdinalIgnoreCase) && source.TryGetColumn(KeyName, out _))
            throw new ArgumentException($"The grouping on '{Column}' cannot use the name '{KeyName}', because the data has a column with that name.");
        if (DatePart is null == Width is null) throw new ArgumentException($"The grouping on '{Column}' needs either a date part or a width.");
        if (DatePart is { } part)
        {
            if (!Enum.IsDefined(part)) throw new ArgumentException($"The grouping on '{Column}' has an unknown date part.");
            if (column.Kind is not (DataKind.Date or DataKind.Empty)) throw new ArgumentException($"Grouping by {part} needs a date column, but '{Column}' is {column.Kind}.");
            return data => PivotKeyColumn.Create(row => data.GetDate(row) is { } date ? GroupDate(date, part) : null);
        }
        if (column.Kind is not (DataKind.Number or DataKind.Empty)) throw new ArgumentException($"Grouping in ranges needs a number column, but '{Column}' is {column.Kind}.");
        if (!(Width > 0)) throw new ArgumentException($"The width of the grouping on '{Column}' must be greater than zero.");
        // A decimal holds exactly 0.3, so values on the edge of a range are placed correctly.
        decimal width = ToDecimal(Width.Value), start = ToDecimal(Start);
        if (width == 0) throw new ArgumentException($"The width of the grouping on '{Column}' is too small.");
        var whole = decimal.IsInteger(width) && decimal.IsInteger(start)
            && Enumerable.Range(0, source.RowCount).All(row => column.GetNumber(row) is not { } number || number == Math.Floor(number));
        return data => PivotKeyColumn.Create(row => data.GetNumber(row) is { } number ? GroupNumber(number, width, start, whole) : null);
    }

    private static (string Label, decimal Order) GroupDate(DateTime date, DatePart part)
    {
        var culture = CultureInfo.InvariantCulture;
        return part switch
        {
            DataSpark.DatePart.Year => (date.ToString("yyyy", culture), date.Year),
            DataSpark.DatePart.Quarter => (string.Create(culture, $"{date:yyyy}-Q{(date.Month + 2) / 3}"), date.Year * 4 + (date.Month - 1) / 3),
            DataSpark.DatePart.Month => (date.ToString("yyyy-MM", culture), date.Year * 12 + date.Month),
            DataSpark.DatePart.Day => (date.ToString("yyyy-MM-dd", culture), date.Date.Ticks),
            DataSpark.DatePart.MonthOfYear => (date.ToString("MMMM", culture), date.Month),
            _ => (date.ToString("dddd", culture), ((int)date.DayOfWeek + 6) % 7)
        };
    }

    private (string Label, decimal Order) GroupNumber(double number, decimal width, decimal start, bool whole)
    {
        try
        {
            var value = ToDecimal(number);
            var from = start + decimal.Floor((value - start) / width) * width;
            // The division can round up to the next range.
            if (from > value) from -= width;
            else if (from + width <= value) from += width;
            var to = from + width;
            return (!whole ? $"{Text(from)} to {Text(to)}" : width == 1 ? Text(from) : $"{Text(from)} to {Text(to - 1)}", from);
        }
        catch (OverflowException)
        {
            throw new ArgumentException($"'{Column}' has numbers that are too large for ranges of this width.");
        }
    }

    // A cast gives different digits on .NET 10 and 11. The text has the digits that were in the data.
    private decimal ToDecimal(double number) =>
        decimal.TryParse(number.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
            ? result
            : throw new ArgumentException($"The grouping on '{Column}' has a number that is too large.");

    // This format leaves out the zeros at the end that a decimal keeps.
    private static string Text(decimal number) => number.ToString("0.############################", CultureInfo.InvariantCulture);
}

/// <summary>The group of each row, for one column of a pivot table's rows or columns.</summary>
internal sealed class PivotKeyColumn(Func<int, string> getText, Comparison<string> compare)
{
    public string GetText(int row) => getText(row);

    public int Compare(string left, string right) => compare(left, right);

    public static PivotKeyColumn Create(DatasetColumn column) => new(row => column.Values[row], column.Compare);

    public static PivotKeyColumn Create(Func<int, (string Label, decimal Order)?> getGroup)
    {
        var order = new Dictionary<string, decimal>(StringComparer.Ordinal);
        return new(row =>
        {
            if (getGroup(row) is not { } group) return string.Empty;
            order[group.Label] = group.Order;
            return group.Label;
        }, (left, right) => left.Length == 0 || right.Length == 0 ? (left.Length == 0).CompareTo(right.Length == 0) : order[left].CompareTo(order[right]));
    }
}
