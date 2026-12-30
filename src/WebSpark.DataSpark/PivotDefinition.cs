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
    Maximum
}

/// <summary>Describes a pivot table. It holds no data, so it can be saved as JSON and used again.</summary>
public sealed record PivotDefinition
{
    /// <summary>A name for the saved view.</summary>
    public string? Name { get; init; }

    /// <summary>The columns whose values become rows.</summary>
    public IReadOnlyList<string> Rows { get; init; } = [];

    /// <summary>The columns whose values become columns.</summary>
    public IReadOnlyList<string> Columns { get; init; } = [];

    /// <summary>The column to calculate with. Only <see cref="Aggregate.Count"/> can go without one.</summary>
    public string? Value { get; init; }

    /// <summary>What to calculate.</summary>
    public Aggregate Aggregate { get; init; }

    /// <summary>Filters to apply first. A row must match all of them.</summary>
    public IReadOnlyList<DataFilter> Filters { get; init; } = [];
}
