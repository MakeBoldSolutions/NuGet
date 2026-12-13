using System.Diagnostics;
using System.Globalization;
using System.Net;
using Microsoft.Extensions.Logging;
using WebSpark.HttpClientUtility.ClientService;
using WebSpark.HttpClientUtility.Utilities.Logging;

namespace WebSpark.HttpClientUtility.OpenTelemetry;

/// <summary>
/// Wraps an <see cref="IHttpClientService"/> and records a span for each request.
/// </summary>
/// <remarks>
/// The span covers the whole operation, including retries; <c>HttpClient</c> instrumentation adds a
/// child span for each attempt. Tags follow the OpenTelemetry HTTP semantic conventions, and URLs
/// are redacted. Only traces are produced here: for metrics, subscribe to .NET's own
/// <c>System.Net.Http</c> meter.
/// </remarks>
public class OpenTelemetryHttpClientService : IHttpClientService, IDisposable
{
    private readonly IHttpClientService _innerService;
    private readonly ILogger<OpenTelemetryHttpClientService> _logger;
    // Static: an ActivitySource is meant to live for the process, not one per scoped instance.
    private static readonly ActivitySource Source = new(ActivitySourceName, HttpActivityTags.LibraryVersion);

    /// <summary>
    /// Activity source name for HTTP client telemetry.
    /// </summary>
    public const string ActivitySourceName = "WebSpark.HttpClientUtility.HttpClient";

    /// <summary>
    /// Initializes a new instance of the OpenTelemetryHttpClientService.
    /// </summary>
    /// <param name="innerService">The underlying HTTP client service to instrument.</param>
    /// <param name="logger">Logger for diagnostic messages.</param>
    public OpenTelemetryHttpClientService(
        IHttpClientService innerService,
        ILogger<OpenTelemetryHttpClientService> logger)
    {
        _innerService = innerService ?? throw new ArgumentNullException(nameof(innerService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public HttpClient CreateConfiguredClient()
    {
        return _innerService.CreateConfiguredClient();
    }

    /// <inheritdoc/>
    public async Task<HttpResponseContent<TResult>> DeleteAsync<TResult>(Uri requestUri, CancellationToken cancellationToken = default)
    {
        return await ExecuteWithTelemetryAsync(
            "DELETE",
            requestUri,
            () => _innerService.DeleteAsync<TResult>(requestUri, cancellationToken)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<HttpResponseContent<T>> GetAsync<T>(Uri requestUri, CancellationToken cancellationToken)
    {
        return await ExecuteWithTelemetryAsync(
            "GET",
            requestUri,
            () => _innerService.GetAsync<T>(requestUri, cancellationToken)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<HttpResponseContent<TResult>> PostAsync<T, TResult>(Uri requestUri, T payload, CancellationToken cancellationToken = default)
    {
        return await ExecuteWithTelemetryAsync(
            "POST",
            requestUri,
            () => _innerService.PostAsync<T, TResult>(requestUri, payload, cancellationToken)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<HttpResponseContent<TResult>> PostAsync<T, TResult>(Uri requestUri, T payload, Dictionary<string, string> headers, CancellationToken cancellationToken = default)
    {
        return await ExecuteWithTelemetryAsync(
            "POST",
            requestUri,
            () => _innerService.PostAsync<T, TResult>(requestUri, payload, headers, cancellationToken)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<HttpResponseContent<TResult>> PutAsync<T, TResult>(Uri requestUri, T payload, CancellationToken cancellationToken = default)
    {
        return await ExecuteWithTelemetryAsync(
            "PUT",
            requestUri,
            () => _innerService.PutAsync<T, TResult>(requestUri, payload, cancellationToken)).ConfigureAwait(false);
    }

    /// <summary>
    /// Executes an HTTP operation inside a span.
    /// </summary>
    /// <typeparam name="TResult">The type of the HTTP response content.</typeparam>
    /// <param name="method">The HTTP method being executed.</param>
    /// <param name="requestUri">The request URI.</param>
    /// <param name="operation">The operation to execute.</param>
    /// <returns>The result of the HTTP operation.</returns>
    private async Task<HttpResponseContent<TResult>> ExecuteWithTelemetryAsync<TResult>(
        string method,
        Uri requestUri,
        Func<Task<HttpResponseContent<TResult>>> operation)
    {
        var safeUrl = LoggingUtility.SanitizeUrl(requestUri.OriginalString);

        // Create a span for this HTTP client operation
        using var activity = Source.StartActivity($"http.client.{method.ToLowerInvariant()}");

        if (activity != null)
        {
            activity.SetRequest(method, safeUrl);

            _logger.LogDebug(
                "Starting HTTP {Method} request to {Uri} [TraceId: {TraceId}, SpanId: {SpanId}]",
                method, safeUrl, activity.TraceId, activity.SpanId);
        }

        var stopwatch = Stopwatch.StartNew();

        try
        {
            // Execute the actual HTTP operation
            var result = await operation().ConfigureAwait(false);

            stopwatch.Stop();

            // Add response information to the activity
            if (activity != null)
            {
                activity.SetResponse(result.StatusCode);

                if (!result.IsSuccess)
                {
                    activity.SetFailure(((int)result.StatusCode).ToString(CultureInfo.InvariantCulture), result.ErrorMessage);
                }

                _logger.LogDebug(
                    "Completed HTTP {Method} request to {Uri} [TraceId: {TraceId}, SpanId: {SpanId}, StatusCode: {StatusCode}, Duration: {Duration}ms]",
                    method, safeUrl, activity.TraceId, activity.SpanId, result.StatusCode, stopwatch.ElapsedMilliseconds);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            // Create a failure result with telemetry
            var failureResult = HttpResponseContent<TResult>.Failure(
                $"HTTP Request Exception: {ex.Message}",
                HttpStatusCode.ServiceUnavailable);

            failureResult.ElapsedMilliseconds = stopwatch.ElapsedMilliseconds;
            failureResult.CompletionDate = DateTime.UtcNow;

            // Record exception in the activity
            if (activity != null)
            {
                activity.SetFailure(ex.GetType().FullName!, ex.Message);
                activity.AddException(ex);

                _logger.LogError(ex,
                    "HTTP {Method} request to {Uri} failed [TraceId: {TraceId}, SpanId: {SpanId}, Duration: {Duration}ms]",
                    method, safeUrl, activity.TraceId, activity.SpanId, stopwatch.ElapsedMilliseconds);
            }

            return failureResult;
        }
    }

    /// <summary>
    /// Disposes the wrapped inner service.
    /// </summary>
    public void Dispose()
    {
        if (_innerService is IDisposable disposableService)
        {
            disposableService.Dispose();
        }

        GC.SuppressFinalize(this);
    }
}
