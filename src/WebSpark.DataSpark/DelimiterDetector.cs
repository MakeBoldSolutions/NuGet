namespace WebSpark.DataSpark;

/// <summary>Works out which character separates the values, or refuses when that is not clear.</summary>
internal static class DelimiterDetector
{
    public const int SampleLength = 64 * 1024;
    private const string Candidates = ",;\t|";

    public static char Detect(ReadOnlySpan<char> sample, bool isComplete)
    {
        var records = CountPerRecord(sample, isComplete);
        // The loader reports empty data. Without any candidate there is one column, and every delimiter reads it the same way.
        if (records.TrueForAll(counts => Array.TrueForAll(counts, count => count == 0))) return Candidates[0];

        // The first record has the column names, so the real delimiter must be in it.
        var possible = Enumerable.Range(0, Candidates.Length).Where(index => records[0][index] > 0 && (records.Count == 1 || records.Skip(1).Any(counts => counts[index] > 0))).ToArray();
        // With one possibility left, uneven rows are not a reason to doubt it. The loader then names the line that is wrong.
        if (possible.Length > 1) possible = [.. possible.Where(index => records.TrueForAll(counts => counts[index] == records[0][index]))];
        return possible.Length == 1
            ? Candidates[possible[0]]
            : throw new CsvFormatException("It is not clear whether a comma, semicolon, tab or pipe separates the values. Set CsvLoadOptions.Delimiter and turn DetectDelimiter off.");
    }

    /// <summary>Counts each candidate in each record, leaving out quoted text.</summary>
    private static List<int[]> CountPerRecord(ReadOnlySpan<char> sample, bool isComplete)
    {
        var records = new List<int[]>();
        var counts = new int[Candidates.Length];
        var isQuoted = false;
        var isEmpty = true;
        foreach (var character in sample)
        {
            if (character is '\r' or '\n' && !isQuoted)
            {
                if (!isEmpty) records.Add(counts);
                counts = new int[Candidates.Length];
                isEmpty = true;
                continue;
            }
            isEmpty = false;
            if (character == '"') isQuoted = !isQuoted;
            else if (!isQuoted && Candidates.IndexOf(character) is >= 0 and var index) counts[index]++;
        }
        // A sample can end in the middle of a record, and then its counts are too low.
        if (!isEmpty && (isComplete || records.Count == 0)) records.Add(counts);
        return records;
    }
}

/// <summary>Reads text that was already taken from a reader, and then the rest of it. The inner reader stays open.</summary>
internal sealed class ReplayReader(ReadOnlyMemory<char> start, TextReader rest) : TextReader
{
    public override int Peek() => start.Length > 0 ? start.Span[0] : rest.Peek();

    public override int Read()
    {
        if (start.Length == 0) return rest.Read();
        var next = start.Span[0];
        start = start[1..];
        return next;
    }

    public override int Read(char[] buffer, int index, int count) => Read(buffer.AsSpan(index, count));

    public override int Read(Span<char> buffer) => start.Length > 0 ? Replay(buffer) : rest.Read(buffer);

    public override Task<int> ReadAsync(char[] buffer, int index, int count) => ReadAsync(buffer.AsMemory(index, count)).AsTask();

    public override ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default) =>
        start.Length > 0 ? new(Replay(buffer.Span)) : rest.ReadAsync(buffer, cancellationToken);

    private int Replay(Span<char> buffer)
    {
        var length = Math.Min(buffer.Length, start.Length);
        start.Span[..length].CopyTo(buffer);
        start = start[length..];
        return length;
    }
}
