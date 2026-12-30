using System.Text.Json.Serialization;

namespace WebSpark.DataSpark;

/// <summary>How two columns are compared.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ComparisonKind>))]
public enum ComparisonKind
{
    /// <summary>Two number columns: how closely they follow a straight line.</summary>
    Correlation,
    /// <summary>A number column, summarized for each value of the other column.</summary>
    Groups,
    /// <summary>The number of rows for each pair of values.</summary>
    Counts
}

/// <summary>
/// How two columns relate. Only rows with a value in both columns are used, so values from different rows are never paired.
/// <see cref="Kind"/> tells which one of <see cref="Correlation"/>, <see cref="Groups"/> and <see cref="Counts"/> is set.
/// </summary>
public sealed class ColumnComparison
{
    private ColumnComparison(ComparisonKind kind, DatasetColumn x, DatasetColumn y, int usedRowCount)
    {
        Kind = kind;
        X = x.Name;
        Y = y.Name;
        UsedRowCount = usedRowCount;
        ExcludedRowCount = x.Values.Count - usedRowCount;
    }

    /// <summary>How the columns were compared.</summary>
    public ComparisonKind Kind { get; }

    /// <summary>The first column. For <see cref="ComparisonKind.Groups"/>, the column that makes the groups.</summary>
    public string X { get; }

    /// <summary>The second column. For <see cref="ComparisonKind.Groups"/>, the number column that is summarized.</summary>
    public string Y { get; }

    /// <summary>The number of rows with a value in both columns.</summary>
    public int UsedRowCount { get; }

    /// <summary>The number of rows left out because one or both values are blank.</summary>
    public int ExcludedRowCount { get; }

    /// <summary>The correlation, or null for another kind of comparison.</summary>
    public CorrelationSummary? Correlation { get; private init; }

    /// <summary>One summary for each group, or null for another kind of comparison. Numbers and dates sort by value.</summary>
    public IReadOnlyList<GroupSummary>? Groups { get; private init; }

    /// <summary>The row counts, with <see cref="X"/> as rows and <see cref="Y"/> as columns, or null for another kind of comparison.</summary>
    public PivotTable? Counts { get; private init; }

    internal static ColumnComparison Create(Dataset data, string x, string y, ComparisonKind? kind, int maxCells)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCells);
        var first = data[x];
        var second = data[y];
        if (first == second) throw new ArgumentException($"Choose two different columns. Both are '{first.Name}'.", nameof(y));
        var rows = Enumerable.Range(0, data.RowCount).Where(row => first.Values[row].Length > 0 && second.Values[row].Length > 0).ToArray();
        switch (kind ?? Choose(first, second))
        {
            case ComparisonKind.Correlation:
                RequireNumbers(first);
                RequireNumbers(second);
                return new(ComparisonKind.Correlation, first, second, rows.Length)
                {
                    Correlation = CorrelationSummary.Create([.. rows.Select(row => new ChartPoint(first.GetNumber(row)!.Value, second.GetNumber(row)!.Value))])
                };
            case ComparisonKind.Groups:
                // With two number columns, the first one makes the groups.
                var (group, value) = second.Kind != DataKind.Number && first.Kind == DataKind.Number ? (second, first) : (first, second);
                RequireNumbers(value);
                return new(ComparisonKind.Groups, group, value, rows.Length) { Groups = Summarize(group, value, rows, maxCells) };
            case ComparisonKind.Counts:
                return new(ComparisonKind.Counts, first, second, rows.Length)
                {
                    Counts = data.Pivot(new() { Rows = [first.Name], Columns = [second.Name], Filters = [DataFilter.Exclude(first.Name, ""), DataFilter.Exclude(second.Name, "")] }, maxCells)
                };
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind of comparison is unknown.");
        }
    }

    private static ComparisonKind Choose(DatasetColumn first, DatasetColumn second) =>
        (first.Kind == DataKind.Number, second.Kind == DataKind.Number) switch
        {
            (true, true) => ComparisonKind.Correlation,
            (false, false) => ComparisonKind.Counts,
            _ => ComparisonKind.Groups
        };

    private static void RequireNumbers(DatasetColumn column)
    {
        if (column.Kind is not (DataKind.Number or DataKind.Empty))
            throw new ArgumentException($"This comparison needs a number column, but '{column.Name}' is {column.Kind}.");
    }

    private static GroupSummary[] Summarize(DatasetColumn group, DatasetColumn value, int[] rows, int maxGroups)
    {
        var numbers = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (!numbers.TryGetValue(group.Values[row], out var list))
            {
                if (numbers.Count == maxGroups)
                    throw new InvalidOperationException($"The comparison would have more than {maxGroups:N0} groups. Group by a column with fewer different values, or filter the data.");
                numbers[group.Values[row]] = list = [];
            }
            list.Add(value.GetNumber(row)!.Value);
        }
        return [.. numbers.OrderBy(pair => pair.Key, Comparer<string>.Create(group.Compare)).Select(pair =>
        {
            var sorted = pair.Value.Order().ToArray();
            return new GroupSummary(pair.Key, sorted.Length, NumberSummary.FromSorted(sorted), BoxPlot.FromSorted(sorted));
        })];
    }
}

/// <summary>The numbers of one group in a comparison.</summary>
/// <param name="Value">The value that all rows of the group share.</param>
/// <param name="Count">The number of rows.</param>
/// <param name="Numbers">Statistics for the group.</param>
/// <param name="BoxPlot">The values needed to draw a box plot of the group.</param>
public sealed record GroupSummary(string Value, int Count, NumberSummary Numbers, BoxPlot BoxPlot);

/// <summary>One point of a scatter chart.</summary>
/// <param name="X">The horizontal position.</param>
/// <param name="Y">The vertical position.</param>
public readonly record struct ChartPoint(double X, double Y);

/// <summary>A straight line through the points of a scatter chart, fitted by least squares.</summary>
/// <param name="Slope">How much Y changes when X goes up by one.</param>
/// <param name="Intercept">Y where X is zero.</param>
public sealed record TrendLine(double Slope, double Intercept)
{
    /// <summary>Gets the height of the line. Outside the range of the data, this is only a guess.</summary>
    /// <param name="x">The horizontal position.</param>
    /// <returns>The value of Y on the line.</returns>
    public double At(double x) => Slope * x + Intercept;
}

/// <summary>How closely two number columns follow a straight line. This does not show that one causes the other.</summary>
/// <param name="Coefficient">
/// Pearson's correlation, from -1 (one falls as the other rises) through 0 (no straight-line relation) to 1 (both rise together).
/// Null when there are fewer than three points or a column has only one value.
/// </param>
/// <param name="TrendLine">The best straight line, or null when there are fewer than three points or X has only one value.</param>
/// <param name="Points">Every point, in row order.</param>
public sealed record CorrelationSummary(double? Coefficient, TrendLine? TrendLine, IReadOnlyList<ChartPoint> Points)
{
    // Any two points make a perfect line, which says nothing about the data.
    private const int MinimumPoints = 3;

    internal static CorrelationSummary Create(ChartPoint[] points)
    {
        var xVaries = points.Any(point => point.X != points[0].X);
        var yVaries = points.Any(point => point.Y != points[0].Y);
        if (points.Length < MinimumPoints || !xVaries) return new(null, null, Array.AsReadOnly(points));
        var meanX = points.Average(point => point.X);
        var meanY = points.Average(point => point.Y);
        double sumXX = 0, sumYY = 0, sumXY = 0;
        foreach (var point in points)
        {
            var x = point.X - meanX;
            var y = point.Y - meanY;
            sumXX += x * x;
            sumYY += y * y;
            sumXY += x * y;
        }
        // Rounding would otherwise give a level line a tiny slope.
        var slope = yVaries ? sumXY / sumXX : 0;
        var line = new TrendLine(slope, yVaries ? meanY - slope * meanX : points[0].Y);
        var coefficient = sumXY / (Math.Sqrt(sumXX) * Math.Sqrt(sumYY));
        // Extremely large or small numbers can go past what a double can hold.
        return new(
            yVaries && double.IsFinite(coefficient) ? Math.Clamp(coefficient, -1, 1) : null,
            double.IsFinite(line.Slope) && double.IsFinite(line.Intercept) ? line : null,
            Array.AsReadOnly(points));
    }
}
