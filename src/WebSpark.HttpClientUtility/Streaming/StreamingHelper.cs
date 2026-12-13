using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;

namespace WebSpark.HttpClientUtility.Streaming;

/// <summary>
/// Provides streaming capabilities for HTTP responses to handle large payloads efficiently.
/// </summary>
/// <remarks>
/// The <see cref="JsonSerializerOptions"/> overload uses reflection-based JSON deserialization.
/// For trimmed or Native AOT applications, use the <see cref="JsonTypeInfo{T}"/> overload.
/// </remarks>
public static class StreamingHelper
{
    /// <summary>
    /// The default threshold in bytes above which responses should be streamed rather than loaded into memory.
    /// </summary>
    public const long DefaultStreamingThreshold = 10 * 1024 * 1024; // 10 MB

    /// <summary>
    /// Buffer size for stream reading operations.
    /// </summary>
    private const int _bufferSize = 8192; // 8 KB buffer

    /// <summary>
    /// Processes an HTTP response using streaming for large payloads and efficient memory usage.
    /// </summary>
    /// <typeparam name="T">The target type for deserialization.</typeparam>
    /// <param name="response">The HTTP response message to process.</param>
    /// <param name="streamingThreshold">The size threshold in bytes above which streaming should be used.</param>
    /// <param name="jsonOptions">JSON serializer options for deserialization.</param>
    /// <param name="logger">Logger for recording processing information.</param>
    /// <param name="correlationId">Correlation ID for tracking the operation.</param>
    /// <param name="cancellationToken">Cancellation token for the operation.</param>
    /// <returns>The deserialized object of type T, or null if deserialization fails.</returns>
    [RequiresUnreferencedCode("JSON deserialization uses reflection. For AOT scenarios, use the JsonTypeInfo overload.")]
    [RequiresDynamicCode("JSON deserialization may require runtime code generation. For AOT scenarios, use the JsonTypeInfo overload.")]
    public static Task<T?> ProcessResponseAsync<T>(
        HttpResponseMessage response,
        long streamingThreshold,
        JsonSerializerOptions jsonOptions,
        ILogger logger,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(jsonOptions);

        return ProcessCoreAsync(
            response,
            streamingThreshold,
            (stream, ct) => JsonSerializer.DeserializeAsync<T>(stream, jsonOptions, ct),
            json => JsonSerializer.Deserialize<T>(json, jsonOptions),
            logger,
            correlationId,
            cancellationToken);
    }

    /// <summary>
    /// Processes an HTTP response using streaming for large payloads, reading JSON with
    /// caller-supplied metadata (for example from a <c>JsonSerializerContext</c>). No reflection is
    /// used, so this overload is safe for trimmed and Native AOT applications.
    /// </summary>
    /// <typeparam name="T">The target type for deserialization.</typeparam>
    /// <param name="response">The HTTP response message to process.</param>
    /// <param name="streamingThreshold">The size threshold in bytes above which streaming should be used.</param>
    /// <param name="jsonTypeInfo">The JSON metadata for <typeparamref name="T"/>.</param>
    /// <param name="logger">Logger for recording processing information.</param>
    /// <param name="correlationId">Correlation ID for tracking the operation.</param>
    /// <param name="cancellationToken">Cancellation token for the operation.</param>
    /// <returns>The deserialized object of type T, or null if deserialization fails.</returns>
    public static Task<T?> ProcessResponseAsync<T>(
        HttpResponseMessage response,
        long streamingThreshold,
        JsonTypeInfo<T> jsonTypeInfo,
        ILogger logger,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);

        return ProcessCoreAsync(
            response,
            streamingThreshold,
            (stream, ct) => JsonSerializer.DeserializeAsync(stream, jsonTypeInfo, ct),
            json => JsonSerializer.Deserialize(json, jsonTypeInfo),
            logger,
            correlationId,
            cancellationToken);
    }

    private static async Task<T?> ProcessCoreAsync<T>(
        HttpResponseMessage response,
        long streamingThreshold,
        Func<Stream, CancellationToken, ValueTask<T?>> deserializeStream,
        Func<string, T?> deserializeString,
        ILogger logger,
        string correlationId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentException.ThrowIfNullOrEmpty(correlationId);

        if (response.Content == null)
        {
            logger.LogWarning("Response or content is null [CorrelationId: {CorrelationId}]", correlationId);
            return default;
        }

        // Only JSON errors are handled (in the two methods below). A dropped connection or a
        // cancellation while reading the body must reach the caller, or a failed download would
        // look like a successful, empty response.

        // Special case: If the expected type is string, just return the raw content
        if (typeof(T) == typeof(string))
        {
            logger.LogDebug("Returning raw string content without JSON deserialization [CorrelationId: {CorrelationId}]", correlationId);
            var rawContent = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            // Return null/empty as appropriate for string type
            if (string.IsNullOrWhiteSpace(rawContent))
            {
                logger.LogWarning("Response content is empty or whitespace [CorrelationId: {CorrelationId}]", correlationId);
                return default;
            }

            return (T)(object)rawContent;
        }

        var contentLength = response.Content.Headers.ContentLength;
        var shouldStream = contentLength.HasValue && contentLength.Value > streamingThreshold;

        logger.LogDebug(
            "Processing response - ContentLength: {ContentLength}, Threshold: {Threshold}, UseStreaming: {UseStreaming} [CorrelationId: {CorrelationId}]",
            contentLength ?? -1, streamingThreshold, shouldStream, correlationId);

        return shouldStream
            ? await DeserializeStreamedAsync(response, deserializeStream, logger, correlationId, cancellationToken).ConfigureAwait(false)
            : await DeserializeBufferedAsync(response, deserializeString, logger, correlationId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Deserializes a large payload straight from the network stream.
    /// </summary>
    private static async Task<T?> DeserializeStreamedAsync<T>(
        HttpResponseMessage response,
        Func<Stream, CancellationToken, ValueTask<T?>> deserializeStream,
        ILogger logger,
        string correlationId,
        CancellationToken cancellationToken)
    {
        logger.LogDebug("Using streaming deserialization [CorrelationId: {CorrelationId}]", correlationId);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var result = await deserializeStream(stream, cancellationToken).ConfigureAwait(false);

            logger.LogDebug("Streaming deserialization completed successfully [CorrelationId: {CorrelationId}]", correlationId);
            return result;
        }
        catch (JsonException jsonEx)
        {
            logger.LogWarning(jsonEx,
                "JSON deserialization failed during streaming [CorrelationId: {CorrelationId}]", correlationId);
            return default;
        }
    }

    /// <summary>
    /// Deserializes a smaller payload after reading it in full.
    /// </summary>
    private static async Task<T?> DeserializeBufferedAsync<T>(
        HttpResponseMessage response,
        Func<string, T?> deserializeString,
        ILogger logger,
        string correlationId,
        CancellationToken cancellationToken)
    {
        logger.LogDebug("Using standard deserialization [CorrelationId: {CorrelationId}]", correlationId);

        var jsonContent = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(jsonContent))
        {
            logger.LogWarning("Response content is empty or whitespace [CorrelationId: {CorrelationId}]", correlationId);
            return default;
        }

        try
        {
            var result = deserializeString(jsonContent);
            logger.LogDebug("Standard deserialization completed successfully [CorrelationId: {CorrelationId}]", correlationId);
            return result;
        }
        catch (JsonException jsonEx)
        {
            logger.LogWarning(jsonEx, "JSON deserialization failed [CorrelationId: {CorrelationId}]", correlationId);

            // The body may hold personal data, so it is only shown when debugging.
            logger.LogDebug(
                "Response that failed to deserialize [CorrelationId: {CorrelationId}]: {ContentPreview}",
                correlationId, TruncateForLogging(jsonContent, 200));
            return default;
        }
    }

    /// <summary>
    /// Truncates content for logging purposes to avoid overwhelming log entries.
    /// </summary>
    /// <param name="content">The content to truncate.</param>
    /// <param name="maxLength">Maximum length to preserve.</param>
    /// <returns>Truncated content with indication if truncation occurred.</returns>
    public static string TruncateForLogging(string content, int maxLength = 500)
    {
        ArgumentException.ThrowIfNullOrEmpty(content);

        if (content.Length <= maxLength)
        {
            return content;
        }

        return content[..maxLength] + "... [truncated]";
    }
}
