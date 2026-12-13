using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization.Metadata;

namespace WebSpark.HttpClientUtility.RequestResult;

/// <summary>
/// Overloads of <see cref="IHttpRequestResultService.HttpSendRequestResultAsync{T}"/> that read
/// the response with caller-supplied JSON metadata, for trimmed and Native AOT applications.
/// </summary>
/// <example>
/// <code>
/// [JsonSerializable(typeof(Weather))]
/// internal partial class AppJsonContext : JsonSerializerContext;
///
/// var result = await service.HttpSendRequestResultAsync(request, AppJsonContext.Default.Weather);
/// </code>
/// </example>
public static class HttpRequestResultServiceJsonExtensions
{
    /// <summary>
    /// Sends <paramref name="httpSendResults"/> and reads the response with
    /// <paramref name="responseTypeInfo"/> instead of reflection.
    /// </summary>
    /// <typeparam name="T">The response type.</typeparam>
    /// <param name="service">The request service.</param>
    /// <param name="httpSendResults">The request.</param>
    /// <param name="responseTypeInfo">JSON metadata for <typeparamref name="T"/>, usually from a <c>JsonSerializerContext</c>.</param>
    /// <param name="memberName">Name of the calling member (automatically populated).</param>
    /// <param name="filePath">File path of the calling code (automatically populated).</param>
    /// <param name="lineNumber">Line number of the calling code (automatically populated).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The request result.</returns>
    /// <remarks>
    /// The library's own services and its caching layer honor <paramref name="responseTypeInfo"/>:
    /// the response is deserialized with it, and a cached response is stored and read with it.
    /// A custom <see cref="IHttpRequestResultService"/> implementation does not see the metadata.
    /// The request body is the caller's <see cref="HttpContent"/>; build it with the same metadata,
    /// for example <c>JsonContent.Create(value, AppJsonContext.Default.Order)</c>.
    /// </remarks>
    [UnconditionalSuppressMessage("Trimming", "IL2026",
        Justification = "The library's implementations read and cache the response with the supplied JsonTypeInfo; the reflection fallback only runs when no metadata is supplied. Covered by JsonTypeInfoPipelineTests.")]
    [UnconditionalSuppressMessage("AOT", "IL3050",
        Justification = "The library's implementations read and cache the response with the supplied JsonTypeInfo; the reflection fallback only runs when no metadata is supplied. Covered by JsonTypeInfoPipelineTests.")]
    public static Task<HttpRequestResult<T>> HttpSendRequestResultAsync<T>(
        this IHttpRequestResultService service,
        HttpRequestResult<T> httpSendResults,
        JsonTypeInfo<T> responseTypeInfo,
        [CallerMemberName] string memberName = "",
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int lineNumber = 0,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(httpSendResults);
        ArgumentNullException.ThrowIfNull(responseTypeInfo);

        httpSendResults.ResponseTypeInfo = responseTypeInfo;
        return service.HttpSendRequestResultAsync(httpSendResults, memberName, filePath, lineNumber, ct);
    }
}
