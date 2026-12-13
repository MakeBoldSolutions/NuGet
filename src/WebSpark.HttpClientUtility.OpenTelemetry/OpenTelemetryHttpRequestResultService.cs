using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using WebSpark.HttpClientUtility.RequestResult;

namespace WebSpark.HttpClientUtility.OpenTelemetry;

/// <summary>
/// Wraps an <see cref="IHttpRequestResultService"/> and records a span for each request.
/// </summary>
/// <remarks>
/// The span covers the whole operation, including retries; <c>HttpClient</c> instrumentation adds a
/// child span for each attempt. Tags follow the OpenTelemetry HTTP semantic conventions, and URLs
/// are redacted. Only traces are produced here: for metrics, subscribe to .NET's own
/// <c>System.Net.Http</c> meter.
/// </remarks>
public class OpenTelemetryHttpRequestResultService : IHttpRequestResultService, IDisposable, IAsyncDisposable
{
    private readonly IHttpRequestResultService _innerService;
    private readonly ILogger<OpenTelemetryHttpRequestResultService> _logger;
    // Static: an ActivitySource is meant to live for the process, not one per scoped instance.
    private static readonly ActivitySource Source = new(ActivitySourceName, HttpActivityTags.LibraryVersion);

    /// <summary>
    /// Activity source name for HTTP request telemetry.
    /// </summary>
    public const string ActivitySourceName = "WebSpark.HttpClientUtility";

    /// <summary>
    /// Initializes a new instance of the OpenTelemetryHttpRequestResultService.
    /// </summary>
    /// <param name="innerService">The underlying HTTP request service to instrument.</param>
    /// <param name="logger">Logger for diagnostic messages.</param>
    public OpenTelemetryHttpRequestResultService(
        IHttpRequestResultService innerService,
        ILogger<OpenTelemetryHttpRequestResultService> logger)
    {
        _innerService = innerService ?? throw new ArgumentNullException(nameof(innerService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Sends an HTTP request inside a span.
    /// </summary>
    /// <typeparam name="T">The type of the expected response data.</typeparam>
    /// <param name="httpSendResults">The HTTP request result object containing request details.</param>
    /// <param name="memberName">Name of the calling member (automatically populated).</param>
    /// <param name="filePath">File path of the calling code (automatically populated).</param>
    /// <param name="lineNumber">Line number of the calling code (automatically populated).</param>
    /// <param name="ct">Cancellation token to cancel the operation.</param>
    /// <returns>A task representing the asynchronous operation with the HTTP request result.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection. For AOT scenarios, use System.Text.Json source generators.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation. For AOT scenarios, use System.Text.Json source generators.")]
    public async Task<HttpRequestResult<T>> HttpSendRequestResultAsync<T>(
        HttpRequestResult<T> httpSendResults,
        [CallerMemberName] string memberName = "",
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int lineNumber = 0,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(httpSendResults);

        // Create a span for this HTTP request operation
        using var activity = Source.StartActivity("http.request");

        if (activity != null)
        {
            activity.SetRequest(httpSendResults.RequestMethod.Method, httpSendResults.SafeRequestPath);
            activity.SetTag("correlation.id", httpSendResults.CorrelationId);
            activity.SetTag("code.function.name", memberName);
            activity.SetTag("code.file.path", filePath);
            activity.SetTag("code.line.number", lineNumber);

            _logger.LogDebug(
                "Starting HTTP request with OpenTelemetry trace [TraceId: {TraceId}, SpanId: {SpanId}, CorrelationId: {CorrelationId}]",
                activity.TraceId, activity.SpanId, httpSendResults.CorrelationId);
        }

        var stopwatch = Stopwatch.StartNew();

        try
        {
            // Execute the actual HTTP request
            var result = await _innerService.HttpSendRequestResultAsync(
                httpSendResults, memberName, filePath, lineNumber, ct).ConfigureAwait(false);

            stopwatch.Stop();

            // Add response information to the activity
            if (activity != null)
            {
                activity.SetResponse(result.StatusCode);

                if (result.FailureKind != HttpFailureKind.None)
                {
                    activity.SetFailure(
                        result.FailureKind == HttpFailureKind.HttpStatus
                            ? ((int)result.StatusCode).ToString(CultureInfo.InvariantCulture)
                            : result.FailureKind.ToString(),
                        string.Join("; ", result.ErrorList));
                }

                _logger.LogDebug(
                    "Completed HTTP request [TraceId: {TraceId}, SpanId: {SpanId}, StatusCode: {StatusCode}, Duration: {Duration}ms, CorrelationId: {CorrelationId}]",
                    activity.TraceId, activity.SpanId, result.StatusCode, stopwatch.ElapsedMilliseconds, httpSendResults.CorrelationId);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            // Record exception in the activity
            if (activity != null)
            {
                activity.SetFailure(ex.GetType().FullName!, ex.Message);
                activity.AddException(ex);

                _logger.LogError(ex,
                    "HTTP request failed with exception [TraceId: {TraceId}, SpanId: {SpanId}, Duration: {Duration}ms, CorrelationId: {CorrelationId}]",
                    activity.TraceId, activity.SpanId, stopwatch.ElapsedMilliseconds, httpSendResults.CorrelationId);
            }

            // Let the inner service handle the exception processing
            throw;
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

    /// <summary>
    /// Asynchronously disposes the wrapped inner service, preferring the
    /// inner service's <see cref="IAsyncDisposable"/> implementation so its cleanup does not block.
    /// </summary>
    /// <returns>A task that completes when cleanup is finished.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_innerService is IAsyncDisposable asyncDisposableService)
        {
            await asyncDisposableService.DisposeAsync().ConfigureAwait(false);
        }
        else if (_innerService is IDisposable disposableService)
        {
            disposableService.Dispose();
        }

        GC.SuppressFinalize(this);
    }
}
