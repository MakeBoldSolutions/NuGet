using System.Buffers.Binary;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using WebSpark.HttpClientUtility.Authentication;

namespace WebSpark.HttpClientUtility.RequestResult;

/// <summary>
/// Implementation of IHttpRequestResultService that caches successful responses using
/// <see cref="HybridCache"/>.
/// </summary>
/// <remarks>
/// Only the response payload and status are cached. Every caller gets its own
/// <see cref="HttpRequestResult{T}"/> (with its own correlation ID and context) and its own copy of
/// the payload, so one caller's changes never reach another. Concurrent requests for the same key
/// share a single backend call. When an <c>IDistributedCache</c> is registered, HybridCache also
/// uses it as a second tier.
/// Only GET and HEAD requests are cached; other methods always reach the backend, because the cache
/// key does not include the request body and those methods can have side effects.
/// Requests that carry credentials are cached only when the caller sets
/// <see cref="HttpRequestResultBase.CachePartitionKey"/>, so one user never receives another's data.
/// </remarks>
public sealed class HttpRequestResultServiceCache(
    IHttpRequestResultService service,
    ILogger<HttpRequestResultServiceCache> logger,
    HybridCache cache) : IHttpRequestResultService
{
    private readonly HybridCache _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    private readonly ILogger<HttpRequestResultServiceCache> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IHttpRequestResultService _service = service ?? throw new ArgumentNullException(nameof(service));

    /// <summary>
    /// The cached part of a successful response.
    /// </summary>
    /// <typeparam name="T">The response payload type.</typeparam>
    /// <param name="Value">The deserialized payload.</param>
    /// <param name="StatusCode">The response status code.</param>
    /// <param name="CompletionDate">When the response that filled the cache completed (UTC).</param>
    public sealed record CachedResponse<T>(T Value, HttpStatusCode StatusCode, DateTime CompletionDate);

    /// <summary>
    /// Thrown inside the cache factory so an unsuccessful response is returned to its callers
    /// without being cached.
    /// </summary>
    private sealed class UncacheableResponseException<T>(HttpRequestResult<T> result) : Exception("The response was not cacheable.")
    {
        public HttpRequestResult<T> Result { get; } = result;
    }

    /// <summary>
    /// Returns whether responses to <paramref name="method"/> may be cached: only GET and HEAD.
    /// </summary>
    /// <param name="method">The request method.</param>
    /// <returns><see langword="true"/> for GET and HEAD; otherwise <see langword="false"/>.</returns>
    private static bool IsCacheableMethod(HttpMethod method) =>
        method == HttpMethod.Get || method == HttpMethod.Head;

    /// <summary>
    /// Returns whether the request carries credentials, so its response may belong to one user.
    /// </summary>
    private static bool CarriesCredentials<T>(HttpRequestResult<T> request) =>
        request.AuthenticationProvider is not (null or NoAuthenticationProvider)
        || request.RequestHeaders?.Keys.Any(static name =>
            name.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase)) == true;

    /// <summary>
    /// Generates the cache key: a hash of the method, URL, partition, authentication provider name,
    /// headers (except <c>Authorization</c>) and response type.
    /// </summary>
    /// <remarks>
    /// Hashed because header values and URLs can hold secrets, and keys reach logs and distributed
    /// caches. Each part is length-prefixed so that different requests cannot build the same input.
    /// </remarks>
    private static string GenerateCacheKey<T>(HttpRequestResult<T> request)
    {
        var parts = new StringBuilder();
        void Append(string name, string? value) =>
            parts.Append(name).Append(':').Append(value?.Length ?? -1).Append(':').Append(value).Append('|');

        Append("Method", request.RequestMethod.Method);
        Append("Path", request.RequestPath);
        Append("Partition", request.CachePartitionKey);
        Append("Auth", request.AuthenticationProvider?.ProviderName);

        foreach (var header in (request.RequestHeaders ?? [])
            .Where(static h => !h.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
                && !h.Key.Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase))
            .OrderBy(static h => h.Key, StringComparer.OrdinalIgnoreCase))
        {
            Append(header.Key.ToUpperInvariant(), header.Value);
        }

        Append("Type", typeof(T).FullName);

        // Entries written with caller-supplied JSON metadata are stored as bytes, so they get their
        // own key rather than colliding with the reflection-serialized entry for the same type.
        Append("Json", request.ResponseTypeInfo is null ? "Reflection" : "TypeInfo");

        return "WebSpark:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(parts.ToString())));
    }

    /// <summary>
    /// Sends an HTTP request asynchronously with caching support and returns the result.
    /// </summary>
    /// <typeparam name="T">The type of the expected response data</typeparam>
    /// <param name="statusCall">The HTTP request result object containing request details</param>
    /// <param name="memberName">Name of the calling member (automatically populated)</param>
    /// <param name="filePath">File path of the calling code (automatically populated)</param>
    /// <param name="lineNumber">Line number of the calling code (automatically populated)</param>
    /// <param name="ct">Cancellation token to cancel the operation</param>
    /// <returns>A task representing the asynchronous operation with the HTTP request result</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection. For AOT scenarios, use System.Text.Json source generators.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation. For AOT scenarios, use System.Text.Json source generators.")]
    public async Task<HttpRequestResult<T>> HttpSendRequestResultAsync<T>(
        HttpRequestResult<T> statusCall,
        [CallerMemberName] string memberName = "",
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int lineNumber = 0,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(statusCall);

        // Only safe methods are cached. The key does not include the request body, and a POST, PUT,
        // PATCH or DELETE has side effects the server must see every time, so those always go through.
        if (statusCall.CacheDurationMinutes <= 0 || !IsCacheableMethod(statusCall.RequestMethod))
        {
            return await _service.HttpSendRequestResultAsync(statusCall, memberName, filePath, lineNumber, ct).ConfigureAwait(false);
        }

        // The response may be one user's data, and nothing in the request says whose. Only the caller
        // knows, so without a partition key it is never stored or answered from the cache.
        if (CarriesCredentials(statusCall) && string.IsNullOrWhiteSpace(statusCall.CachePartitionKey))
        {
            _logger.LogDebug(
                "Not cached: the request carries credentials and has no CachePartitionKey [CorrelationId: {CorrelationId}]",
                statusCall.CorrelationId);
            return await _service.HttpSendRequestResultAsync(statusCall, memberName, filePath, lineNumber, ct).ConfigureAwait(false);
        }

        var stopwatch = Stopwatch.StartNew();
        var cacheKey = GenerateCacheKey(statusCall);
        var correlationId = statusCall.CorrelationId;
        var cacheDuration = TimeSpan.FromMinutes(statusCall.CacheDurationMinutes);

        // Set only when this caller's request is the one that reaches the backend.
        var fetchedByThisCaller = false;

        var entryOptions = new HybridCacheEntryOptions { Expiration = cacheDuration, LocalCacheExpiration = cacheDuration };

        try
        {
            async ValueTask<HttpRequestResult<T>> FetchAsync(CancellationToken cancel)
            {
                fetchedByThisCaller = true;
                var fresh = await _service.HttpSendRequestResultAsync(statusCall, memberName, filePath, lineNumber, cancel).ConfigureAwait(false);

                if (fresh.ResponseResults is null || !IsSuccess(fresh.StatusCode))
                {
                    // Exceptions are not cached, so a failure is returned without being stored.
                    throw new UncacheableResponseException<T>(fresh);
                }

                return fresh;
            }

            CachedResponse<T> cached;
            if (statusCall.ResponseTypeInfo is { } typeInfo)
            {
                // HybridCache serializes byte[] without reflection; the payload is written and read
                // with the caller's metadata, and every reader gets its own copy.
                var bytes = await _cache.GetOrCreateAsync(
                    cacheKey,
                    async cancel => ToBytes(await FetchAsync(cancel).ConfigureAwait(false), typeInfo),
                    entryOptions,
                    cancellationToken: ct).ConfigureAwait(false);
                cached = FromBytes(bytes, typeInfo);
            }
            else
            {
                cached = await GetOrCreateWithReflectionAsync(cacheKey, FetchAsync, entryOptions, ct).ConfigureAwait(false);
            }

            statusCall.ResponseResults = cached.Value;
            statusCall.StatusCode = cached.StatusCode;
            statusCall.FailureKind = HttpFailureKind.None;
            statusCall.RequestContext["CacheHit"] = !fetchedByThisCaller;

            if (fetchedByThisCaller)
            {
                statusCall.RequestContext["CacheStored"] = true;
                statusCall.RequestContext["CacheDuration"] = cacheDuration;
            }
            else
            {
                statusCall.CompletionDate = DateTime.UtcNow;
                statusCall.RequestContext["CacheAge"] = DateTime.UtcNow - cached.CompletionDate;

                _logger.LogInformation(
                    "Cache hit for {Method} request {RequestPath} [CorrelationId: {CorrelationId}]",
                    statusCall.RequestMethod.Method,
                    statusCall.SafeRequestPath,
                    correlationId);
            }
        }
        catch (UncacheableResponseException<T> uncacheable)
        {
            // This caller's own request failed, or it was waiting on another caller's request that
            // failed. Either way the outcome is copied onto this caller's own result object.
            CopyOutcome(uncacheable.Result, statusCall);
            statusCall.RequestContext["CacheHit"] = false;
            statusCall.RequestContext["CacheStored"] = false;
        }

        stopwatch.Stop();
        statusCall.RequestContext["CacheLayerDurationMs"] = stopwatch.ElapsedMilliseconds;
        return statusCall;
    }

    private static bool IsSuccess(HttpStatusCode statusCode) => (int)statusCode is >= 200 and < 300;

    // HybridCache's default serializer for CachedResponse<T> uses reflection-based System.Text.Json.
    [RequiresUnreferencedCode("HybridCache serializes the cached response with reflection-based System.Text.Json.")]
    [RequiresDynamicCode("HybridCache serializes the cached response with reflection-based System.Text.Json.")]
    private async ValueTask<CachedResponse<T>> GetOrCreateWithReflectionAsync<T>(
        string cacheKey,
        Func<CancellationToken, ValueTask<HttpRequestResult<T>>> fetchAsync,
        HybridCacheEntryOptions entryOptions,
        CancellationToken ct)
    {
        return await _cache.GetOrCreateAsync(
            cacheKey,
            async cancel =>
            {
                var fresh = await fetchAsync(cancel).ConfigureAwait(false);
                return new CachedResponse<T>(fresh.ResponseResults!, fresh.StatusCode, fresh.CompletionDate ?? DateTime.UtcNow);
            },
            entryOptions,
            cancellationToken: ct).ConfigureAwait(false);
    }

    // Byte layout: status code (int32), completion date ticks (int64), then the JSON payload.
    private const int HeaderLength = sizeof(int) + sizeof(long);

    private static byte[] ToBytes<T>(HttpRequestResult<T> fresh, JsonTypeInfo<T> typeInfo)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(fresh.ResponseResults!, typeInfo);
        var bytes = new byte[HeaderLength + json.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)fresh.StatusCode);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(sizeof(int)), (fresh.CompletionDate ?? DateTime.UtcNow).ToUniversalTime().Ticks);
        json.CopyTo(bytes, HeaderLength);
        return bytes;
    }

    private static CachedResponse<T> FromBytes<T>(byte[] bytes, JsonTypeInfo<T> typeInfo)
    {
        var statusCode = (HttpStatusCode)BinaryPrimitives.ReadInt32LittleEndian(bytes);
        var completionDate = new DateTime(BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(sizeof(int))), DateTimeKind.Utc);
        var value = JsonSerializer.Deserialize(bytes.AsSpan(HeaderLength), typeInfo)!;
        return new CachedResponse<T>(value, statusCode, completionDate);
    }

    private static void CopyOutcome<T>(HttpRequestResult<T> source, HttpRequestResult<T> target)
    {
        if (ReferenceEquals(source, target))
        {
            return;
        }

        target.StatusCode = source.StatusCode;
        target.FailureKind = source.FailureKind;
        target.ResponseResults = source.ResponseResults;
        target.CompletionDate = source.CompletionDate;
        target.ElapsedMilliseconds = source.ElapsedMilliseconds;
        target.ErrorList.AddRange(source.ErrorList);
    }
}
