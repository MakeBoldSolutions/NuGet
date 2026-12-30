using System.Text;
using CsvHelper;
using CsvHelper.Configuration;

namespace WebSpark.DataSpark;

/// <summary>Loads CSV data into a <see cref="Dataset"/>. Every row is kept, or the load fails with a clear reason.</summary>
public static class CsvLoader
{
    // The identifier lets StreamReader skip a byte order mark without switching to its lenient UTF-8.
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    /// <summary>Loads CSV text.</summary>
    /// <param name="csv">The CSV text.</param>
    /// <param name="options">Load options, or null for the defaults.</param>
    /// <returns>The loaded dataset.</returns>
    /// <exception cref="CsvFormatException">The data is malformed.</exception>
    public static Dataset Parse(string csv, CsvLoadOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(csv);
        using var reader = new StringReader(csv.TrimStart('\uFEFF'));
        return Load(reader, options);
    }

    /// <summary>Loads CSV data from a reader. The reader stays open.</summary>
    /// <param name="reader">The source of the CSV text.</param>
    /// <param name="options">Load options, or null for the defaults.</param>
    /// <returns>The loaded dataset.</returns>
    /// <exception cref="CsvFormatException">The data is malformed.</exception>
    public static Dataset Load(TextReader reader, CsvLoadOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(reader);
        options ??= new CsvLoadOptions();
        if (options.DetectDelimiter)
        {
            var buffer = new char[DelimiterDetector.SampleLength];
            int length;
            try
            {
                length = reader.ReadBlock(buffer, 0, buffer.Length);
            }
            catch (DecoderFallbackException exception)
            {
                throw NotUtf8(exception);
            }
            (reader, options) = Detect(reader, options, buffer.AsMemory(0, length));
        }
        var builder = new DatasetBuilder(options);
        using var parser = CreateParser(reader, builder.Options);
        try
        {
            while (parser.Read() && builder.Add(parser.Record!, parser.RawRow)) { }
        }
        catch (Exception exception) when (Translate(exception, parser) is { } translated)
        {
            throw translated;
        }
        return builder.Build();
    }

    /// <summary>Loads CSV data from a stream. The stream stays open.</summary>
    /// <param name="stream">The source of the CSV data.</param>
    /// <param name="options">Load options, or null for the defaults.</param>
    /// <param name="cancellationToken">Stops the load.</param>
    /// <returns>The loaded dataset.</returns>
    /// <exception cref="CsvFormatException">The data is malformed or is not in the expected encoding.</exception>
    public static async Task<Dataset> LoadAsync(Stream stream, CsvLoadOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new StreamReader(stream, options?.Encoding ?? StrictUtf8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        return await LoadAsync(reader, options, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Loads CSV data from a reader. The reader stays open.</summary>
    /// <param name="reader">The source of the CSV text.</param>
    /// <param name="options">Load options, or null for the defaults.</param>
    /// <param name="cancellationToken">Stops the load.</param>
    /// <returns>The loaded dataset.</returns>
    /// <exception cref="CsvFormatException">The data is malformed.</exception>
    public static async Task<Dataset> LoadAsync(TextReader reader, CsvLoadOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reader);
        cancellationToken.ThrowIfCancellationRequested();
        options ??= new CsvLoadOptions();
        if (options.DetectDelimiter)
        {
            var buffer = new char[DelimiterDetector.SampleLength];
            int length;
            try
            {
                length = await reader.ReadBlockAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            }
            catch (DecoderFallbackException exception)
            {
                throw NotUtf8(exception);
            }
            (reader, options) = Detect(reader, options, buffer.AsMemory(0, length));
        }
        var builder = new DatasetBuilder(options);
        using var parser = CreateParser(reader, builder.Options);
        try
        {
            while (await parser.ReadAsync().ConfigureAwait(false) && builder.Add(parser.Record!, parser.RawRow))
                cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception exception) when (Translate(exception, parser) is { } translated)
        {
            throw translated;
        }
        return builder.Build();
    }

    private static CsvParser CreateParser(TextReader reader, CsvLoadOptions options) =>
        new(reader, new CsvConfiguration(options.Culture)
        {
            Delimiter = options.Delimiter.ToString(),
            CacheFields = true
        }, leaveOpen: true);

    private static CsvFormatException? Translate(Exception exception, CsvParser parser) => exception switch
    {
        BadDataException => new CsvFormatException(
            $"Line {parser.RawRow} has a misplaced quote. Quote the whole value and double any quotes inside it.", parser.RawRow, exception),
        DecoderFallbackException => NotUtf8(exception),
        _ => null
    };

    private static CsvFormatException NotUtf8(Exception exception) =>
        new("The data is not valid UTF-8. Set CsvLoadOptions.Encoding to the encoding it was saved in.", innerException: exception);

    private static (TextReader Reader, CsvLoadOptions Options) Detect(TextReader reader, CsvLoadOptions options, ReadOnlyMemory<char> sample)
    {
        var isComplete = sample.Length < DelimiterDetector.SampleLength;
        return (new ReplayReader(sample, reader), options with { Delimiter = DelimiterDetector.Detect(sample.Span, isComplete) });
    }
}
