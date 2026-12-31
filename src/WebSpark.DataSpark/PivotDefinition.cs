using System.Text.Json.Serialization;

namespace WebSpark.DataSpark;

/// <summary>What to calculate for each group of rows. Blank values are never treated as zero.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Aggregate>))]
public enum Aggregate
{
    /// <summary>The number of rows, or the number of values that are not blank when a value column is set.</summary>
    Count,
    /// <summary>The number of different values that are not blank.</summary>
    CountDistinct,
    /// <summary>The total.</summary>
    Sum,
    /// <summary>The average.</summary>
    Average,
    /// <summary>The lowest number.</summary>
    Minimum,
    /// <summary>The highest number.</summary>
    Maximum,
    /// <summary>The middle number, or the average of the middle two.</summary>
    Median,
    /// <summary>The sample standard deviation. A group with fewer than two numbers has none.</summary>
    StandardDeviation
}

/// <summary>Whether a pivot table shows its values or their share of a total. A share is a fraction, so 0.25 means 25%.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PivotShare>))]
public enum PivotShare
{
    /// <summary>Shows the values.</summary>
    None,
    /// <summary>Divides each value by the total of the whole table.</summary>
    Total,
    /// <summary>Divides each value by the total of its row.</summary>
    Row,
    /// <summary>Divides each value by the total of its column.</summary>
    Column
}

/// <summary>The order of the rows or columns of a pivot table.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PivotSort>))]
public enum PivotSort
{
    /// <summary>By key. Numbers and dates sort by value, and blank values come last.</summary>
    Key,
    /// <summary>The highest total first. A row or column with no total comes last.</summary>
    HighestTotal,
    /// <summary>The lowest total first. A row or column with no total comes last.</summary>
    LowestTotal
}

/// <summary>Describes a pivot table. It holds no data, so it can be saved as JSON and used again.</summary>
public sealed record PivotDefinition
{
    /// <summary>A name for the saved view.</summary>
    public string? Name { get; init; }

    /// <summary>The columns or groupings whose values become rows.</summary>
    public IReadOnlyList<string> Rows { get; init; } = [];

    /// <summary>The columns or groupings whose values become columns.</summary>
    public IReadOnlyList<string> Columns { get; init; } = [];

    /// <summary>
    /// Puts dates or numbers in groups, such as months or ranges. Each one applies where its name is used in <see cref="Rows"/> or <see cref="Columns"/>.
    /// </summary>
    public IReadOnlyList<PivotGrouping> Groupings { get; init; } = [];

    /// <summary>The column to calculate with. Only <see cref="Aggregate.Count"/> can go without one.</summary>
    public string? Value { get; init; }

    /// <summary>What to calculate.</summary>
    public Aggregate Aggregate { get; init; }

    /// <summary>
    /// Shows each value as a share of a total. Only <see cref="Aggregate.Count"/> and <see cref="Aggregate.Sum"/> can, because their parts add up to the total.
    /// When a total is zero, its shares are null. When a sum mixes positive and negative numbers, shares can be below 0 or above 1.
    /// </summary>
    public PivotShare ShareOf { get; init; }

    /// <summary>The order of the rows.</summary>
    public PivotSort RowSort { get; init; }

    /// <summary>The order of the columns.</summary>
    public PivotSort ColumnSort { get; init; }

    /// <summary>Filters to apply first. A row must match all of them.</summary>
    public IReadOnlyList<DataFilter> Filters { get; init; } = [];
}
