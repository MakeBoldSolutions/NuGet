namespace WebSpark.DataSpark;

/// <summary>A summary of a dataset.</summary>
/// <param name="Name">The dataset name.</param>
/// <param name="RowCount">The number of data rows.</param>
/// <param name="IsTruncated">Whether the row limit left out part of the source.</param>
/// <param name="Columns">One profile for each column, in column order.</param>
public sealed record DatasetProfile(string Name, int RowCount, bool IsTruncated, IReadOnlyList<ColumnProfile> Columns)
{
    internal static DatasetProfile Create(Dataset dataset) =>
        new(dataset.Name, dataset.RowCount, dataset.IsTruncated, [.. dataset.Columns.Select(ColumnProfile.Create)]);
}

/// <summary>A value and the number of rows that have it.</summary>
/// <param name="Value">The value, as it appears in the data.</param>
/// <param name="Count">The number of rows.</param>
public sealed record ValueCount(string Value, int Count);

/// <summary>Statistics for the numbers in a column. Blank values are left out.</summary>
/// <param name="Minimum">The lowest number.</param>
/// <param name="Maximum">The highest number.</param>
/// <param name="Sum">The total.</param>
/// <param name="Mean">The average.</param>
/// <param name="Median">The middle number, or the average of the middle two.</param>
/// <param name="StandardDeviation">The sample standard deviation, or null when there are fewer than two numbers.</param>
public sealed record NumberSummary(double Minimum, double Maximum, double Sum, double Mean, double Median, double? StandardDeviation)
{
    internal static NumberSummary? Create(DatasetColumn column)
    {
        if (column.Kind != DataKind.Number) return null;
        var numbers = Enumerable.Range(0, column.Values.Count).Select(column.GetNumber).OfType<double>().Order().ToArray();
        if (numbers.Length == 0) return null;
        var sum = numbers.Sum();
        var mean = sum / numbers.Length;
        var middle = numbers.Length / 2;
        var median = numbers.Length % 2 == 1 ? numbers[middle] : (numbers[middle - 1] + numbers[middle]) / 2;
        double? deviation = numbers.Length < 2 ? null : Math.Sqrt(numbers.Sum(number => (number - mean) * (number - mean)) / (numbers.Length - 1));
        return new(numbers[0], numbers[^1], sum, mean, median, deviation);
    }
}

/// <summary>A summary of one column. Blank values are counted separately and left out of everything else.</summary>
/// <param name="Name">The column name.</param>
/// <param name="Kind">The type of data.</param>
/// <param name="BlankCount">The number of rows with no value.</param>
/// <param name="NumericCount">The number of rows that hold a number. In a text column, a high count points to a few stray values.</param>
/// <param name="DistinctCount">The number of different values.</param>
/// <param name="Minimum">The first value in order: numerical, by date or alphabetical, depending on the type. Null when every value is blank.</param>
/// <param name="Maximum">The last value in order. Null when every value is blank.</param>
/// <param name="MostCommon">The value in the most rows. The earliest one wins a tie. Null when every value is blank.</param>
/// <param name="LeastCommon">The value in the fewest rows. The earliest one wins a tie. Null when every value is blank.</param>
/// <param name="Numbers">Number statistics, or null when this is not a number column.</param>
public sealed record ColumnProfile(
    string Name, DataKind Kind, int BlankCount, int NumericCount, int DistinctCount,
    string? Minimum, string? Maximum, ValueCount? MostCommon, ValueCount? LeastCommon, NumberSummary? Numbers)
{
    internal static ColumnProfile Create(DatasetColumn column)
    {
        var counts = column.Values.Where(value => value.Length > 0).CountBy(value => value).Select(pair => new ValueCount(pair.Key, pair.Value)).ToArray();
        var order = Comparer<string>.Create(column.Compare);
        return new(
            column.Name, column.Kind, column.Values.Count(value => value.Length == 0), column.CountNumbers(), counts.Length,
            counts.Select(count => count.Value).Min(order), counts.Select(count => count.Value).Max(order),
            counts.MaxBy(count => count.Count), counts.MinBy(count => count.Count), NumberSummary.Create(column));
    }
}
