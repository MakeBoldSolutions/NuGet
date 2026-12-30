namespace WebSpark.DataSpark;

/// <summary>The values that identify one row or column of a <see cref="PivotTable"/>.</summary>
public sealed class PivotKey : IEquatable<PivotKey>
{
    private readonly string[] values;

    internal PivotKey(string[] values)
    {
        this.values = values;
        Values = Array.AsReadOnly(values);
    }

    /// <summary>One value for each grouping column. Blank values are empty strings.</summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>The values as one line of text, with blank values shown as "(blank)".</summary>
    public string Label => string.Join(" / ", values.Select(value => value.Length == 0 ? "(blank)" : value));

    /// <inheritdoc />
    public bool Equals(PivotKey? other) => other is not null && values.AsSpan().SequenceEqual(other.values);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PivotKey);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var value in values) hash.Add(value, StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    /// <inheritdoc />
    public override string ToString() => Label;
}

/// <summary>Grouped rows with a calculated value for each group. Totals come from the source rows, so averages stay correct.</summary>
public sealed class PivotTable
{
    /// <summary>The cell limit used unless another is given.</summary>
    public const int DefaultMaxCells = 100_000;

    private readonly double?[,] cells;

    private PivotTable(PivotDefinition definition, PivotKey[] rows, PivotKey[] columns, double?[,] cells, double?[] rowTotals, double?[] columnTotals, double? grandTotal, int sourceRowCount)
    {
        Definition = definition;
        Rows = Array.AsReadOnly(rows);
        Columns = Array.AsReadOnly(columns);
        this.cells = cells;
        RowTotals = Array.AsReadOnly(rowTotals);
        ColumnTotals = Array.AsReadOnly(columnTotals);
        GrandTotal = grandTotal;
        SourceRowCount = sourceRowCount;
    }

    /// <summary>The definition that produced this table.</summary>
    public PivotDefinition Definition { get; }

    /// <summary>The row keys, in order. Numbers and dates sort by value, and blank values come last.</summary>
    public IReadOnlyList<PivotKey> Rows { get; }

    /// <summary>The column keys, in the same kind of order.</summary>
    public IReadOnlyList<PivotKey> Columns { get; }

    /// <summary>The value of each row across all columns.</summary>
    public IReadOnlyList<double?> RowTotals { get; }

    /// <summary>The value of each column across all rows.</summary>
    public IReadOnlyList<double?> ColumnTotals { get; }

    /// <summary>The value across all rows and columns.</summary>
    public double? GrandTotal { get; }

    /// <summary>The number of data rows that matched the filters.</summary>
    public int SourceRowCount { get; }

    /// <summary>Gets the value of one cell.</summary>
    /// <param name="row">The position in <see cref="Rows"/>.</param>
    /// <param name="column">The position in <see cref="Columns"/>.</param>
    /// <returns>The value, or null when no data falls in the cell.</returns>
    public double? this[int row, int column] => cells[row, column];

    /// <summary>Arranges the table for a chart. Each pivot row is a label and each pivot column is a series.</summary>
    /// <returns>The chart data.</returns>
    public ChartData ToChartData()
    {
        var label = Definition.Value is null ? Definition.Aggregate.ToString() : $"{Definition.Aggregate} of {Definition.Value}";
        var series = Columns.Select((key, column) => new ChartSeries(
            Definition.Columns.Count == 0 ? label : key.Label,
            [.. Enumerable.Range(0, Rows.Count).Select(row => cells[row, column])]));
        return new(Definition.Name ?? label, label, [.. Rows.Select(key => Definition.Rows.Count == 0 ? "All" : key.Label)], [.. series]);
    }

    internal static PivotTable Create(Dataset source, PivotDefinition definition, int maxCells)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCells);
        // JSON can set any of these lists to null.
        definition = definition with { Rows = [.. definition.Rows ?? []], Columns = [.. definition.Columns ?? []], Filters = [.. definition.Filters ?? []] };
        var value = CheckValueColumn(source, definition);
        var data = source.Filter(definition.Filters);
        value = value is null ? null : data[value.Name];
        var rows = new Axis(data, definition.Rows);
        var columns = new Axis(data, definition.Columns);
        var groups = new Dictionary<(int Row, int Column), Accumulator>();
        var rowTotals = new List<Accumulator>();
        var columnTotals = new List<Accumulator>();
        var grandTotal = new Accumulator(definition.Aggregate);
        for (var index = 0; index < data.RowCount; index++)
        {
            var row = rows.Find(index);
            var column = columns.Find(index);
            if ((long)rows.Count * columns.Count > maxCells)
                throw new InvalidOperationException($"The pivot table would have more than {maxCells:N0} cells. Group by columns with fewer different values, or filter the data.");
            if (row == rowTotals.Count) rowTotals.Add(new(definition.Aggregate));
            if (column == columnTotals.Count) columnTotals.Add(new(definition.Aggregate));
            if (!groups.TryGetValue((row, column), out var group)) groups[(row, column)] = group = new(definition.Aggregate);
            group.Add(value, index);
            rowTotals[row].Add(value, index);
            columnTotals[column].Add(value, index);
            grandTotal.Add(value, index);
        }
        var rowOrder = rows.Sort();
        var columnOrder = columns.Sort();
        var cells = new double?[rowOrder.Length, columnOrder.Length];
        for (var row = 0; row < rowOrder.Length; row++)
            for (var column = 0; column < columnOrder.Length; column++)
                cells[row, column] = groups.TryGetValue((rowOrder[row], columnOrder[column]), out var group) ? group.Result : null;
        return new(definition, rows.Keys(rowOrder), columns.Keys(columnOrder), cells,
            Array.ConvertAll(rowOrder, row => rowTotals[row].Result), Array.ConvertAll(columnOrder, column => columnTotals[column].Result),
            grandTotal.Result, data.RowCount);
    }

    private static DatasetColumn? CheckValueColumn(Dataset data, PivotDefinition definition)
    {
        if (!Enum.IsDefined(definition.Aggregate)) throw new ArgumentException("The pivot definition has an unknown aggregate.");
        if (string.IsNullOrEmpty(definition.Value))
            return definition.Aggregate == Aggregate.Count ? null : throw new ArgumentException($"{definition.Aggregate} needs a value column.");
        var column = data[definition.Value];
        if (definition.Aggregate is not (Aggregate.Count or Aggregate.CountDistinct) && column.Kind is not (DataKind.Number or DataKind.Empty))
            throw new ArgumentException($"{definition.Aggregate} needs a number column, but '{column.Name}' is {column.Kind}.");
        return column;
    }

    private sealed class Axis(Dataset data, IReadOnlyList<string> names)
    {
        private readonly DatasetColumn[] columns = [.. names.Select(name => data[name])];
        private readonly Dictionary<PivotKey, int> positions = [];
        private readonly List<PivotKey> keys = [];

        public int Count => keys.Count;

        public int Find(int row)
        {
            var key = new PivotKey(Array.ConvertAll(columns, column => column.Values[row]));
            if (positions.TryGetValue(key, out var position)) return position;
            keys.Add(key);
            return positions[key] = keys.Count - 1;
        }

        public int[] Sort()
        {
            var order = Enumerable.Range(0, keys.Count).ToArray();
            Array.Sort(order, (left, right) =>
            {
                for (var index = 0; index < columns.Length; index++)
                {
                    var result = columns[index].Compare(keys[left].Values[index], keys[right].Values[index]);
                    if (result != 0) return result;
                }
                return 0;
            });
            return order;
        }

        public PivotKey[] Keys(int[] order) => Array.ConvertAll(order, position => keys[position]);
    }

    private sealed class Accumulator(Aggregate aggregate)
    {
        private readonly HashSet<string>? distinct = aggregate == Aggregate.CountDistinct ? new(StringComparer.Ordinal) : null;
        private int count;
        private double sum;
        private double minimum = double.PositiveInfinity;
        private double maximum = double.NegativeInfinity;

        public double? Result => aggregate switch
        {
            Aggregate.Count => count,
            Aggregate.CountDistinct => distinct!.Count,
            _ when count == 0 => null,
            Aggregate.Sum => sum,
            Aggregate.Average => sum / count,
            Aggregate.Minimum => minimum,
            _ => maximum
        };

        public void Add(DatasetColumn? column, int row)
        {
            if (column is not null && column.Values[row].Length == 0) return;
            count++;
            distinct?.Add(column!.Values[row]);
            if (column?.GetNumber(row) is not { } number) return;
            sum += number;
            minimum = Math.Min(minimum, number);
            maximum = Math.Max(maximum, number);
        }
    }
}
