namespace WebSpark.DataSpark;

/// <summary>One column of a <see cref="Dataset"/>.</summary>
public sealed class DatasetColumn
{
    private readonly string[] values;
    private readonly double[]? numbers;
    private readonly DateTime[]? dates;
    private readonly ValueParser parser;

    private DatasetColumn(string name, int index, DataKind kind, string[] values, double[]? numbers, DateTime[]? dates, ValueParser parser)
    {
        Name = name;
        Index = index;
        Kind = kind;
        this.values = values;
        this.numbers = numbers;
        this.dates = dates;
        this.parser = parser;
        Values = Array.AsReadOnly(values);
    }

    /// <summary>The column name. Names are unique within a dataset, ignoring case.</summary>
    public string Name { get; }

    /// <summary>The position of the column, counted from 0.</summary>
    public int Index { get; }

    /// <summary>The type of data in the column.</summary>
    public DataKind Kind { get; }

    /// <summary>The original text of each row. Blank values are empty strings.</summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>Gets the number in a row.</summary>
    /// <param name="row">The row, counted from 0.</param>
    /// <returns>The number, or null when the value is blank or this is not a number column.</returns>
    public double? GetNumber(int row) => values[row].Length > 0 && numbers is not null ? numbers[row] : null;

    /// <summary>Gets the date in a row.</summary>
    /// <param name="row">The row, counted from 0.</param>
    /// <returns>The date, or null when the value is blank or this is not a date column.</returns>
    public DateTime? GetDate(int row) => values[row].Length > 0 && dates is not null ? dates[row] : null;

    internal static DatasetColumn Infer(string name, int index, string[] values, ValueParser parser)
    {
        if (values.All(value => value.Length == 0)) return new(name, index, DataKind.Empty, values, null, null, parser);
        // Dates match exact formats, so they go first: with thousands separators allowed, 31.12.2025 also reads as a number.
        if (TryConvert<DateTime>(values, parser.TryDate, out var dates)) return new(name, index, DataKind.Date, values, null, dates, parser);
        if (TryConvert<double>(values, parser.TryNumber, out var numbers)) return new(name, index, DataKind.Number, values, numbers, null, parser);
        return new(name, index, DataKind.Text, values, null, null, parser);
    }

    // The type stays the same after filtering, so a saved view does not change meaning with its filters.
    internal DatasetColumn Select(int[] rows) =>
        new(Name, Index, Kind, Pick(values, rows), numbers is null ? null : Pick(numbers, rows), dates is null ? null : Pick(dates, rows), parser);

    internal int CountNumbers() => Kind switch
    {
        DataKind.Number => values.Count(value => value.Length > 0),
        DataKind.Text => values.Count(value => value.Length > 0 && parser.TryNumber(value, out _)),
        _ => 0
    };

    /// <summary>Orders two values by the column's type. Blank values come last.</summary>
    internal int Compare(string left, string right)
    {
        if (left.Length == 0 || right.Length == 0) return (left.Length == 0).CompareTo(right.Length == 0);
        var order = 0;
        if (Kind == DataKind.Number && parser.TryNumber(left, out var leftNumber) && parser.TryNumber(right, out var rightNumber))
            order = leftNumber.CompareTo(rightNumber);
        else if (Kind == DataKind.Date && parser.TryDate(left, out var leftDate) && parser.TryDate(right, out var rightDate))
            order = leftDate.CompareTo(rightDate);
        else
            order = StringComparer.OrdinalIgnoreCase.Compare(left, right);
        return order != 0 ? order : string.CompareOrdinal(left, right);
    }

    private delegate bool Converter<T>(string value, out T result);

    private static bool TryConvert<T>(string[] values, Converter<T> convert, out T[] result)
    {
        result = new T[values.Length];
        for (var row = 0; row < values.Length; row++)
            if (values[row].Length > 0 && !convert(values[row], out result[row])) return false;
        return true;
    }

    private static T[] Pick<T>(T[] source, int[] rows) => Array.ConvertAll(rows, row => source[row]);
}
