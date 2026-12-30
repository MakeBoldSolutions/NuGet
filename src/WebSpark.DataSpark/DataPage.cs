using System.Globalization;
using System.Text.Json.Serialization;

namespace WebSpark.DataSpark;

/// <summary>Sorts rows by one column, using its type. Blank values always come last.</summary>
/// <param name="Column">The column to sort by.</param>
/// <param name="Descending">Whether the highest value comes first.</param>
public sealed record DataSort(string Column, bool Descending = false);

/// <summary>Describes one page of rows.</summary>
public sealed record DataPageRequest
{
    /// <summary>The number of matching rows to skip.</summary>
    public int Skip { get; init; }

    /// <summary>The number of rows to return.</summary>
    public int Take { get; init; } = 25;

    /// <summary>Words to look for, ignoring case. A row matches when every word is somewhere in it, in any order and any column.</summary>
    public string? Search { get; init; }

    /// <summary>The columns to search, or null for all of them.</summary>
    public IReadOnlyList<string>? SearchColumns { get; init; }

    /// <summary>The columns to sort by, with the most important one first. Rows that are equal keep their original order.</summary>
    public IReadOnlyList<DataSort> Sort { get; init; } = [];

    /// <summary>Filters to apply first. A row must match all of them.</summary>
    public IReadOnlyList<DataFilter> Filters { get; init; } = [];
}

/// <summary>One page of rows from a <see cref="Dataset"/>.</summary>
/// <param name="TotalCount">The number of rows in the dataset.</param>
/// <param name="MatchCount">The number of rows that match the filters and the search, on all pages.</param>
/// <param name="Rows">The rows on this page. Each has one value for every column, and blank values are empty strings.</param>
public sealed record DataPage(int TotalCount, int MatchCount, IReadOnlyList<IReadOnlyList<string>> Rows)
{
    /// <summary>The most rows on a page unless another limit is given.</summary>
    public const int DefaultMaxTake = 1_000;

    internal static DataPage Create(Dataset data, DataPageRequest request, int maxTake)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxTake);
        if (request.Skip < 0) throw new ArgumentException("Skip cannot be negative.", nameof(request));
        if (request.Take <= 0) throw new ArgumentException("Take must be greater than zero.", nameof(request));
        // JSON can set any of these lists to null.
        var sorts = (request.Sort ?? []).Select(sort => (Column: data[sort.Column], sort.Descending)).DistinctBy(sort => sort.Column).ToArray();
        var tests = (request.Filters ?? []).Select(filter => filter.CreateTest(data)).ToList();
        DatasetColumn[] searched = request.SearchColumns is null ? [.. data.Columns] : [.. request.SearchColumns.Select(name => data[name])];
        foreach (var word in SplitWords(request.Search))
            tests.Add(row => Array.Exists(searched, column => column.Values[row].Contains(word, StringComparison.OrdinalIgnoreCase)));
        var rows = data.FindRows([.. tests]);
        if (sorts.Length > 0) Array.Sort(rows, (left, right) =>
        {
            foreach (var (column, descending) in sorts)
                if (column.CompareRows(left, right, descending) is not 0 and var order) return order;
            return left.CompareTo(right);
        });
        return new(data.RowCount, rows.Length, [.. rows.Skip(request.Skip).Take(Math.Min(request.Take, maxTake)).Select(data.GetRow)]);
    }

    internal static string[] SplitWords(string? text) => text?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];
}

/// <summary>One page of rows in the form that DataTables expects. The JSON names are fixed.</summary>
/// <param name="Draw">The number of the request, so DataTables can ignore an answer that arrives late.</param>
/// <param name="RecordsTotal">The number of rows in the dataset.</param>
/// <param name="RecordsFiltered">The number of rows that match the search, on all pages.</param>
/// <param name="Data">The rows on this page. Encode the values when you show them.</param>
public sealed record DataTablesPage(
    [property: JsonPropertyName("draw")] int Draw,
    [property: JsonPropertyName("recordsTotal")] int RecordsTotal,
    [property: JsonPropertyName("recordsFiltered")] int RecordsFiltered,
    [property: JsonPropertyName("data")] IReadOnlyList<IReadOnlyList<string>> Data)
{
    internal static DataTablesPage Create(Dataset data, Func<string, string?> getValue, int maxTake)
    {
        ArgumentNullException.ThrowIfNull(getValue);
        var searched = new List<string>();
        var filters = new List<DataFilter>();
        // A column that the page adds itself, such as a button, has no data.
        var columns = new List<DatasetColumn?>();
        for (; columns.Count < MaxColumns && getValue($"columns[{columns.Count}][data]") is { } source;)
        {
            var name = $"columns[{columns.Count}]";
            var column = source.Length == 0 ? null : FindColumn(data, source, name);
            columns.Add(column);
            if (column is null) continue;
            if (IsOn(name + "[searchable]")) searched.Add(column.Name);
            foreach (var word in DataPage.SplitWords(getValue(name + "[search][value]"))) filters.Add(DataFilter.Contains(column.Name, word));
        }
        var sorts = new List<DataSort>();
        for (var index = 0; index < columns.Count && getValue($"order[{index}][column]") is not null; index++)
        {
            var position = ReadNumber($"order[{index}][column]");
            if (position < 0 || position >= columns.Count) throw new ArgumentException($"The DataTables request sorts by column {position}, which it does not describe.");
            if (columns[position] is { } column && IsOn($"columns[{position}][orderable]"))
                sorts.Add(new(column.Name, string.Equals(getValue($"order[{index}][dir]"), "desc", StringComparison.OrdinalIgnoreCase)));
        }
        var length = ReadNumber("length");
        var page = data.GetPage(new()
        {
            Skip = ReadNumber("start"),
            Take = length == -1 ? maxTake : length,
            Search = getValue("search[value]"),
            SearchColumns = columns.Count == 0 ? null : searched,
            Sort = sorts,
            Filters = filters
        }, maxTake);
        return new(ReadNumber("draw"), page.TotalCount, page.MatchCount, page.Rows);

        bool IsOn(string name) => !string.Equals(getValue(name), "false", StringComparison.OrdinalIgnoreCase);

        int ReadNumber(string name) => int.TryParse(getValue(name), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw new ArgumentException($"The DataTables request has no valid '{name}'.");
    }

    // Stops a request that describes columns without end.
    private const int MaxColumns = 1_000;

    private static DatasetColumn FindColumn(Dataset data, string source, string name) =>
        int.TryParse(source, NumberStyles.None, CultureInfo.InvariantCulture, out var position) && position < data.Columns.Count
            ? data.Columns[position]
            : throw new ArgumentException($"The DataTables request has no valid '{name}[data]'. Rows are arrays, so it must be the position of a column.");
}
