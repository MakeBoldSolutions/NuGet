using System.Diagnostics.CodeAnalysis;

namespace WebSpark.DataSpark;

/// <summary>A table of data in memory. It never changes after it is loaded, so threads can share it.</summary>
public sealed class Dataset
{
    private readonly DatasetColumn[] columns;
    private readonly Dictionary<string, DatasetColumn> columnsByName;

    internal Dataset(string name, DatasetColumn[] columns, int rowCount, bool isTruncated)
    {
        Name = name;
        this.columns = columns;
        columnsByName = columns.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);
        Columns = Array.AsReadOnly(columns);
        RowCount = rowCount;
        IsTruncated = isTruncated;
    }

    /// <summary>The name of the dataset.</summary>
    public string Name { get; }

    /// <summary>The columns, in their original order.</summary>
    public IReadOnlyList<DatasetColumn> Columns { get; }

    /// <summary>The number of data rows, not counting the header.</summary>
    public int RowCount { get; }

    /// <summary>Whether <see cref="CsvLoadOptions.MaxRows"/> left out part of the source.</summary>
    public bool IsTruncated { get; }

    /// <summary>Gets a column by name, ignoring case.</summary>
    /// <param name="name">The column name.</param>
    /// <exception cref="ArgumentException">There is no such column.</exception>
    public DatasetColumn this[string name] =>
        TryGetColumn(name, out var column) ? column : throw new ArgumentException($"The dataset has no column named '{name}'.", nameof(name));

    /// <summary>Finds a column by name, ignoring case.</summary>
    /// <param name="name">The column name.</param>
    /// <param name="column">The column, when found.</param>
    /// <returns>Whether the column exists.</returns>
    public bool TryGetColumn(string? name, [NotNullWhen(true)] out DatasetColumn? column)
    {
        column = null;
        return name is not null && columnsByName.TryGetValue(name, out column);
    }

    /// <summary>Gets the text of every value in a row.</summary>
    /// <param name="row">The row, counted from 0.</param>
    /// <returns>The values, in column order. Blank values are empty strings.</returns>
    public IReadOnlyList<string> GetRow(int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, RowCount);
        return Array.ConvertAll(columns, column => column.Values[row]);
    }

    /// <summary>Keeps the rows that match every filter. Column types stay the same.</summary>
    /// <param name="filters">The filters to apply.</param>
    /// <returns>A new dataset with the matching rows.</returns>
    /// <exception cref="ArgumentException">A filter is incomplete or does not suit its column.</exception>
    public Dataset Filter(params IEnumerable<DataFilter> filters)
    {
        ArgumentNullException.ThrowIfNull(filters);
        var tests = filters.Select(filter => filter.CreateTest(this)).ToArray();
        if (tests.Length == 0) return this;
        var rows = Enumerable.Range(0, RowCount).Where(row => Array.TrueForAll(tests, test => test(row))).ToArray();
        return new Dataset(Name, Array.ConvertAll(columns, column => column.Select(rows)), rows.Length, IsTruncated);
    }

    /// <summary>Summarizes every column.</summary>
    /// <returns>One profile for each column, in column order.</returns>
    public DatasetProfile Profile() => DatasetProfile.Create(this);

    /// <summary>Groups the rows and calculates a value for each group.</summary>
    /// <param name="definition">What to group by and what to calculate.</param>
    /// <param name="maxCells">The most cells the result may have. This protects a website from a pivot on two columns with many different values.</param>
    /// <returns>The pivot table.</returns>
    /// <exception cref="ArgumentException">The definition is incomplete or does not suit the data.</exception>
    /// <exception cref="InvalidOperationException">The result would have more than <paramref name="maxCells"/> cells.</exception>
    public PivotTable Pivot(PivotDefinition definition, int maxCells = PivotTable.DefaultMaxCells) => PivotTable.Create(this, definition, maxCells);

    /// <summary>
    /// Shows how two columns relate. Two number columns give a correlation and trend line, a number column and another column give statistics for each group,
    /// and two other columns give a table of counts. Rows with a blank in either column are left out and counted.
    /// </summary>
    /// <param name="x">The first column.</param>
    /// <param name="y">The second column.</param>
    /// <param name="kind">
    /// The kind of comparison, or null to choose by column type. Use <see cref="ComparisonKind.Groups"/> when a number is really a category, such as a priority from 1 to 4.
    /// </param>
    /// <param name="maxCells">The most groups or cells the result may have. This protects a website from columns with many different values.</param>
    /// <returns>The comparison.</returns>
    /// <exception cref="ArgumentException">A column does not exist or does not suit the comparison, or both are the same.</exception>
    /// <exception cref="InvalidOperationException">The result would have more than <paramref name="maxCells"/> groups or cells.</exception>
    public ColumnComparison Compare(string x, string y, ComparisonKind? kind = null, int maxCells = PivotTable.DefaultMaxCells) =>
        ColumnComparison.Create(this, x, y, kind, maxCells);
}
