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
        var rows = FindRows(tests);
        return new Dataset(Name, Array.ConvertAll(columns, column => column.Select(rows)), rows.Length, IsTruncated);
    }

    /// <summary>
    /// Gets one page of rows, after filtering, searching and sorting. Use it to show a large dataset without sending all of it to the browser.
    /// For DataTables, use <see cref="GetDataTablesPage"/>.
    /// </summary>
    /// <param name="request">Which rows to return.</param>
    /// <param name="maxTake">The most rows to return, however many are asked for. This protects a website from very large pages.</param>
    /// <returns>The page.</returns>
    /// <exception cref="ArgumentException">The request is out of range, or names a column that does not exist.</exception>
    public DataPage GetPage(DataPageRequest request, int maxTake = DataPage.DefaultMaxTake) => DataPage.Create(this, request, maxTake);

    /// <summary>
    /// Answers the request that <see href="https://datatables.net/manual/server-side">DataTables</see> sends with server-side processing on.
    /// Return the result as JSON. Each row is an array with every column, in the order of <see cref="Columns"/>.
    /// </summary>
    /// <param name="getValue">Finds a request value by name, or returns null. In ASP.NET Core, use <c>name => Request.Query[name]</c>, or <c>Request.Form</c> for a POST.</param>
    /// <param name="maxTake">The most rows to return, also when DataTables asks for all of them.</param>
    /// <returns>The page, in the form DataTables expects.</returns>
    /// <remarks>Regular expressions are searched for as plain text, because a visitor could send one that runs for a very long time.</remarks>
    /// <exception cref="ArgumentException">The request is not a valid DataTables request for this dataset. On a website, answer with status 400.</exception>
    public DataTablesPage GetDataTablesPage(Func<string, string?> getValue, int maxTake = DataPage.DefaultMaxTake) => DataTablesPage.Create(this, getValue, maxTake);

    /// <summary>Writes the dataset as CSV text, with a header.</summary>
    /// <param name="options">Export options, or null for the defaults.</param>
    /// <returns>The CSV text.</returns>
    public string ToCsv(CsvExportOptions? options = null) => CsvExport.ToText(CreateRecords(), options);

    /// <summary>Writes the dataset as CSV, with a header. The writer stays open.</summary>
    /// <param name="writer">Where to write the CSV text.</param>
    /// <param name="options">Export options, or null for the defaults.</param>
    /// <param name="cancellationToken">Stops the export.</param>
    /// <returns>A task that ends when everything is written.</returns>
    public Task WriteCsvAsync(TextWriter writer, CsvExportOptions? options = null, CancellationToken cancellationToken = default) =>
        CsvExport.WriteAsync(writer, CreateRecords(), options, cancellationToken);

    internal int[] FindRows(Func<int, bool>[] tests) =>
        [.. Enumerable.Range(0, RowCount).Where(row => Array.TrueForAll(tests, test => test(row)))];

    private IEnumerable<IReadOnlyList<string>> CreateRecords() =>
        Enumerable.Range(0, RowCount).Select(GetRow).Prepend(Array.ConvertAll(columns, column => column.Name));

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
