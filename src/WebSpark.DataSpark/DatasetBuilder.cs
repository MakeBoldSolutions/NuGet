namespace WebSpark.DataSpark;

/// <summary>Collects parsed records into columns.</summary>
internal sealed class DatasetBuilder
{
    private readonly HashSet<string> missingValues;
    private string[]? names;
    private List<string>[] columns = [];
    private int rowCount;
    private bool truncated;

    public DatasetBuilder(CsvLoadOptions options)
    {
        if (options.MaxRows is <= 0) throw new ArgumentOutOfRangeException(nameof(options), "MaxRows must be greater than zero.");
        if (options.Delimiter is '"' or '\r' or '\n') throw new ArgumentException("The delimiter cannot be a quote or a line break.", nameof(options));
        Options = options;
        missingValues = new HashSet<string>(options.MissingValues.Select(value => value.Trim()), StringComparer.OrdinalIgnoreCase);
    }

    public CsvLoadOptions Options { get; }

    /// <summary>Adds one record. Returns false once the row limit is reached.</summary>
    public bool Add(string[] record, int lineNumber)
    {
        if (names is null)
        {
            names = CreateNames(Options.HasHeader ? record : new string?[record.Length]);
            columns = [.. names.Select(_ => new List<string>())];
            if (Options.HasHeader) return true;
        }
        if (rowCount == Options.MaxRows)
        {
            truncated = true;
            return false;
        }
        // A trailing delimiter adds only blank values, so ignoring them loses nothing.
        var tooLong = record.Length > names.Length && record.Skip(names.Length).Any(value => !string.IsNullOrWhiteSpace(value));
        if (tooLong || (record.Length < names.Length && !Options.AllowShortRows))
            throw new CsvFormatException($"The row ending on line {lineNumber} has {record.Length} values, but there are {names.Length} columns.", lineNumber);
        for (var index = 0; index < columns.Length; index++)
            columns[index].Add(index < record.Length ? Clean(record[index]) : string.Empty);
        rowCount++;
        return true;
    }

    public Dataset Build()
    {
        if (names is null) throw new CsvFormatException("The data is empty.");
        var parser = new ValueParser(Options.Culture, Options.NumberStyles, Options.DateFormats);
        var result = names.Select((name, index) => DatasetColumn.Infer(name, index, [.. columns[index]], parser));
        return new Dataset(Options.Name, [.. result], rowCount, truncated);
    }

    private string Clean(string value) =>
        string.IsNullOrWhiteSpace(value) || (missingValues.Count > 0 && missingValues.Contains(value.Trim())) ? string.Empty : value;

    private static string[] CreateNames(string?[] headers)
    {
        // Real headers keep their names; only blank and repeated ones are changed.
        var originals = headers.Select(header => header?.Trim() ?? string.Empty).ToArray();
        var reserved = new HashSet<string>(originals, StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return [.. originals.Select((original, index) =>
        {
            var name = original.Length == 0 ? $"Column {index + 1}" : original;
            var candidate = name;
            for (var number = 2; used.Contains(candidate) || (candidate != original && reserved.Contains(candidate)); number++)
                candidate = $"{name} ({number})";
            used.Add(candidate);
            return candidate;
        })];
    }
}
