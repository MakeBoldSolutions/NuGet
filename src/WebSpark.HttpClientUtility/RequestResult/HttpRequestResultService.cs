using System.Diagnostics;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Runtime.CompilerServices;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Polly;
using WebSpark.HttpClientUtility.Authentication;
using WebSpark.HttpClientUtility.CurlService;
using WebSpark.HttpClientUtility.Streaming;
using WebSpark.HttpClientUtility.Utilities.Logging;

namespace WebSpark.HttpClientUtility.RequestResult;


/// <summary>
/// The HttpRequestResultService class serves as the core service for sending HTTP requests.
/// </summary>
/// <remarks>
/// This service implements standardized logging and error handling patterns
/// to ensure consistent behavior across all HTTP requests.
/// </remarks>
public class HttpRequestResultService(
    ILogger<HttpRequestResultService> _logger,
    IConfiguration _configuration,
    HttpClient httpClient) : IHttpRequestResultService, IDisposable, IAsyncDisposable
{
    // One options instance for every response: System.Text.Json caches type metadata per instance.
    private static readonly JsonSerializerOptions ResponseJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
        IgnoreReadOnlyFields = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        MaxDepth = 32,
    };

    // Identifies the library honestly, e.g. "WebSpark.HttpClientUtility/3.0.0".
    private static readonly string DefaultUserAgent = BuildDefaultUserAgent();

    private bool _disposed;
    private readonly HttpClient _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    private readonly ILogger<HttpRequestResultService> _logger = _logger ?? throw new ArgumentNullException(nameof(_logger));
    private readonly CurlCommandSaver _curlCommandSaver = new(_logger, _configuration);
    // Responses with a Content-Length above this are deserialized from the network stream.
    private readonly long _streamingThreshold = ReadStreamingThreshold(_configuration);

    /// <summary>
    /// Reads <c>HttpClient:StreamingThreshold</c> (bytes). A missing, invalid or negative value
    /// means <see cref="StreamingHelper.DefaultStreamingThreshold"/>.
    /// </summary>
    private static long ReadStreamingThreshold(IConfiguration? configuration)
    {
        var configured = configuration?["HttpClient:StreamingThreshold"];
        return long.TryParse(configured, NumberStyles.Integer, CultureInfo.InvariantCulture, out var threshold) && threshold >= 0
            ? threshold
            : StreamingHelper.DefaultStreamingThreshold;
    }

    [RequiresUnreferencedCode("JSON serialization uses reflection. For AOT scenarios, use System.Text.Json source generators.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation. For AOT scenarios, use System.Text.Json source generators.")]
    private async Task<HttpRequestResult<T>> ProcessHttpResponseAsync<T>(HttpResponseMessage? response, HttpRequestResult<T> httpSendResults, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(httpSendResults);

        if (response is null)
        {
            httpSendResults.StatusCode = HttpStatusCode.InternalServerError;
            httpSendResults.AddError("Response was null");
            return httpSendResults;
        }

        httpSendResults.StatusCode = response.StatusCode;

        // Log response details
        LoggingUtility.LogRequestCompletion(
            _logger,
            httpSendResults.RequestMethod.Method,
            httpSendResults.RequestPath,
            (int)response.StatusCode,
            httpSendResults.ElapsedMilliseconds,
            httpSendResults.CorrelationId);        // Use StreamingHelper for efficient processing of large responses
        try
        {
            // With caller-supplied metadata (the JsonTypeInfo overloads) no reflection is used.
            httpSendResults.ResponseResults = httpSendResults.ResponseTypeInfo is { } typeInfo
                ? await StreamingHelper.ProcessResponseAsync(
                    response,
                    _streamingThreshold,
                    typeInfo,
                    _logger,
                    httpSendResults.CorrelationId,
                    ct).ConfigureAwait(false)
                : await StreamingHelper.ProcessResponseAsync<T>(
                    response,
                    _streamingThreshold,
                    ResponseJsonOptions,
                    _logger,
                    httpSendResults.CorrelationId,
                    ct).ConfigureAwait(false);

            if (!httpSendResults.IsSuccessStatusCode)
            {
                httpSendResults.FailureKind = HttpFailureKind.HttpStatus;
            }

            // 204 and 205 have no body by definition, and a HEAD response never carries one.
            var bodyExpected = response.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.ResetContent)
                && httpSendResults.RequestMethod != HttpMethod.Head;

            if (httpSendResults.ResponseResults == null && bodyExpected)
            {
                if (httpSendResults.IsSuccessStatusCode)
                {
                    httpSendResults.FailureKind = HttpFailureKind.InvalidResponse;
                }

                httpSendResults.AddError("Failed to deserialize response to expected type");
            }
        }
        catch (JsonException ex)
        {
            // Create rich context for this exception
            var contextData = new Dictionary<string, object>
            {
                ["ResponseStatusCode"] = response.StatusCode,
                ["ResponseContentLength"] = response.Content.Headers.ContentLength ?? 0,
                ["ExpectedType"] = typeof(T).Name
            };

            // Log with rich context
            ErrorHandlingUtility.LogException(
                ex,
                _logger,
                "JSON Deserialization",
                httpSendResults.CorrelationId,
                contextData);

            // Add to error list with context
            httpSendResults.FailureKind = HttpFailureKind.InvalidResponse;
            httpSendResults.ProcessException(ex, "Failed to deserialize response");
        }

        return httpSendResults;
    }

    private static string BuildDefaultUserAgent()
    {
        var assembly = typeof(HttpRequestResultService).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? "0.0.0";

        // Drop source-link build metadata ("3.0.0+abc123") from the advertised version.
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        return $"WebSpark.HttpClientUtility/{(plus >= 0 ? version[..plus] : version)}";
    }

    private static void ValidateHttpSendResults(HttpRequestResultBase httpSendResults)
    {
        if (httpSendResults == null)
        {
            throw new ArgumentNullException(nameof(httpSendResults), "The 'httpSendResults' parameter cannot be null.");
        }

        if (string.IsNullOrWhiteSpace(httpSendResults.RequestPath))
        {
            throw new ArgumentException("The 'RequestPath' property in 'httpSendResults' cannot be null, empty, or whitespace.", nameof(httpSendResults.RequestPath));
        }
    }

    /// <summary>
    /// Creates an HTTP request message from the provided request result base.
    /// </summary>
    /// <param name="httpSendResults">The HTTP request result base containing request details</param>
    /// <returns>A configured HttpRequestMessage ready to be sent</returns>
    public HttpRequestMessage CreateHttpRequest(HttpRequestResultBase httpSendResults)
    {
        ArgumentNullException.ThrowIfNull(httpSendResults);

        var request = new HttpRequestMessage(httpSendResults.RequestMethod, httpSendResults.RequestPath);

        // Add the correlation ID as a header for distributed tracing
        request.Headers.Add("X-Correlation-ID", httpSendResults.CorrelationId);

        if (httpSendResults.RequestHeaders != null)
        {
            foreach (var header in httpSendResults.RequestHeaders)
            {
                request.Headers.Add(header.Key, header.Value);
            }
        }

        if (request.Headers.UserAgent.Count == 0)
        {
            request.Headers.TryAddWithoutValidation("User-Agent", DefaultUserAgent);
        }

        if (request.Headers.Accept.Count == 0)
        {
            request.Headers.Add("Accept", "application/json");
        }

        if (httpSendResults.RequestBody != null)
        {
            request.Content = httpSendResults.RequestBody;
        }

        return request;
    }

    /// <summary>
    /// Makes a request to the specified URL and returns the response.
    /// </summary>
    /// <typeparam name="T">The type of the expected response data.</typeparam>
    /// <param name="httpSendResults">A container for the URL to make the GET request to, and the expected response data.</param>
    /// <param name="memberName">Name of the calling member (automatically populated)</param>
    /// <param name="filePath">File path of the calling code (automatically populated)</param>
    /// <param name="lineNumber">Line number of the calling code (automatically populated)</param>
    /// <param name="ct">The cancellation token to cancel the operation.</param>
    /// <returns>A container for the response data and any relevant error information.</returns>
    /// <remarks>
    /// This method implements a standardized error handling strategy:
    /// 1. Network errors (HttpRequestException) are logged as errors and returned as ServiceUnavailable
    /// 2. Timeouts are logged as warnings and returned as GatewayTimeout; the caller's own cancellation as RequestTimeout
    /// 3. Server errors (5xx) are logged as errors and returned with original status code
    /// 4. Client errors (4xx) are logged as warnings and returned with original status code
    /// 5. Unexpected errors are logged as errors and returned as InternalServerError
    /// <see cref="HttpRequestResultBase.FailureKind"/> says which of these happened.
    /// </remarks>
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

        // Start timing the operation
        var stopwatch = Stopwatch.StartNew();

        // Kept outside the try block so a failed request can still report its retries.
        HttpRequestMessage? sentRequest = null;

        // HttpClient.Timeout stops applying once headers arrive, so the same budget is applied here to
        // the whole exchange, including reading the body.
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (_httpClient.Timeout != Timeout.InfiniteTimeSpan)
        {
            budget.CancelAfter(_httpClient.Timeout);
        }

        // The same request object may be sent more than once.
        httpSendResults.FailureKind = HttpFailureKind.None;
        httpSendResults.FinalUrl = null;

        try
        {
            // Log the beginning of the request
            LoggingUtility.LogRequestStart(
                _logger,
                httpSendResults.RequestMethod.Method,
                httpSendResults.RequestPath,
                httpSendResults.CorrelationId);

            // Store caller context information
            httpSendResults.RequestContext["CallerMemberName"] = memberName;
            httpSendResults.RequestContext["CallerFilePath"] = filePath;
            httpSendResults.RequestContext["CallerLineNumber"] = lineNumber;

            // Step 1: Validate input data
            ValidateHttpSendResults(httpSendResults);

            // Step 2: Create the HTTP request with JSON content
            using var request = CreateHttpRequest(httpSendResults);
            sentRequest = request;

            // Default to JSON
            // "text/plain" is what new StringContent(json) sets by default, so it counts as unset. Any
            // other media type was chosen by the caller and is sent as it is.
            if (request.Content != null && (request.Content.Headers.ContentType?.MediaType is null or "text/plain"))
            {
                request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            }

            // The request body is StringContent, which is buffered and can be read again, so
            // logging it does not consume what will be sent.
            if (request.Content != null && httpSendResults.IsDebugEnabled)
            {
                var contentString = await request.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                _logger.LogDebug(
                    "Request Content [CorrelationId: {CorrelationId}]: {Content}",
                    httpSendResults.CorrelationId,
                    contentString);
            }

            // The authentication handler on the client applies this provider on every attempt.
            if (httpSendResults.AuthenticationProvider is not null)
            {
                request.Options.Set(AuthenticationHandler.ProviderOption, httpSendResults.AuthenticationProvider);
            }

            // Save the curl command for debugging
            await _curlCommandSaver.SaveCurlCommandAsync(request, memberName, filePath, lineNumber).ConfigureAwait(false);

            // Step 4: Send the HTTP request
            _logger.LogDebug(
                "Sending HTTP {Method} request to {Url} [CorrelationId: {CorrelationId}]",
                request.Method.Method,
                LoggingUtility.SanitizeUrl(request.RequestUri?.ToString() ?? string.Empty),
                httpSendResults.CorrelationId);

            // ResponseHeadersRead returns as soon as headers arrive, so a large body can be
            // deserialized from the network stream instead of being buffered in full first.
            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, budget.Token)
                .ConfigureAwait(false);

            httpSendResults.FinalUrl = (response.RequestMessage?.RequestUri ?? request.RequestUri)?.AbsoluteUri;

            // Step 5: Handle response - HttpClient automatically follows redirects when AllowAutoRedirect=true
            // The final response after following redirects is what we receive here
            // If we still get a redirect status, log it for diagnostic purposes
            if (response.StatusCode == HttpStatusCode.MovedPermanently || 
                response.StatusCode == HttpStatusCode.Redirect ||
                response.StatusCode == HttpStatusCode.RedirectKeepVerb ||
                response.StatusCode == HttpStatusCode.RedirectMethod)
            {
                // This should rarely happen if AllowAutoRedirect is enabled
                // Log as informational since HttpClient should have followed it
                _logger.LogInformation(
                    "Redirect response received (Status: {StatusCode}). Original: {OriginalUrl}, Final: {FinalUrl} [CorrelationId: {CorrelationId}]",
                    response.StatusCode,
                    LoggingUtility.SanitizeUrl(request.RequestUri?.ToString() ?? string.Empty),
                    LoggingUtility.SanitizeUrl(response.RequestMessage?.RequestUri?.ToString() ?? "unknown"),
                    httpSendResults.CorrelationId);
                
                // Don't treat as error - HttpClient handles redirects automatically
                httpSendResults.StatusCode = response.StatusCode;
            }

            RetryTracking.CopyTo(request, httpSendResults.RequestContext);

            // Step 6: Process the response
            var result = await ProcessHttpResponseAsync(response, httpSendResults, budget.Token).ConfigureAwait(false);

            // Record the timing information
            stopwatch.Stop();
            result.ElapsedMilliseconds = stopwatch.ElapsedMilliseconds;
            result.CompletionDate = DateTime.UtcNow;

            return result;
        }
        catch (Exception caught)
        {
            // Tell the caller's cancellation apart from running out of time, however it surfaced.
            var ex = caught is OperationCanceledException and not TaskCanceledException { InnerException: TimeoutException }
                    && budget.IsCancellationRequested && !ct.IsCancellationRequested
                ? new TaskCanceledException($"The request did not complete within the HttpClient timeout of {_httpClient.Timeout.TotalSeconds} seconds.", new TimeoutException(caught.Message, caught))
                : caught;

            // Stop the timer
            stopwatch.Stop();
            httpSendResults.ElapsedMilliseconds = stopwatch.ElapsedMilliseconds;
            httpSendResults.CompletionDate = DateTime.UtcNow;
            RetryTracking.CopyTo(sentRequest, httpSendResults.RequestContext);

            // Handle exception based on its type
            return await HandleExceptionAsync<T>(ex, httpSendResults, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Handles exceptions that occur during HTTP requests in a standardized way.
    /// </summary>
    /// <typeparam name="T">The type of the expected response.</typeparam>
    /// <param name="exception">The exception that occurred.</param>
    /// <param name="httpSendResults">The HTTP request results object.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>An HTTP request result with appropriate error information.</returns>
    private Task<HttpRequestResult<T>> HandleExceptionAsync<T>(
    Exception exception,
    HttpRequestResult<T> httpSendResults,
    CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(httpSendResults);

        // Get operation context for logging
        string operationName = $"HTTP {httpSendResults.RequestMethod.Method} {httpSendResults.SafeRequestPath}";

        // Process the exception to add context and record in error list
        Exception enrichedException = httpSendResults.ProcessException(exception, $"Error during {operationName}");

        // Set the appropriate status code based on the exception type
        httpSendResults.StatusCode = ErrorHandlingUtility.DetermineStatusCodeForException(exception);
        httpSendResults.FailureKind = ct.IsCancellationRequested && exception is OperationCanceledException
            ? HttpFailureKind.Canceled
            : ErrorHandlingUtility.DetermineFailureKind(exception);

        // Different handling based on exception type
        switch (exception)
        {
            case ArgumentNullException or ArgumentException:
                // Client-side validation error
                ErrorHandlingUtility.LogException(
                    enrichedException,
                    _logger,
                    operationName,
                    httpSendResults.CorrelationId);
                break;

            case HttpRequestException httpEx:
                // HTTP communication error
                _logger.Log(
                    httpEx.StatusCode.HasValue && (int)httpEx.StatusCode.Value < 500
                        ? LogLevel.Warning
                        : LogLevel.Error,
                    enrichedException,
                    "HTTP request failed with status {StatusCode}: {Message} [CorrelationId: {CorrelationId}]",
                    httpEx.StatusCode,
                    httpEx.Message,
                    httpSendResults.CorrelationId);
                break;

            case OperationCanceledException or TaskCanceledException:
                // Request was canceled
                _logger.LogWarning(
                    enrichedException,
                    "Request operation canceled [CorrelationId: {CorrelationId}]",
                    httpSendResults.CorrelationId);
                break;

            case ExecutionRejectedException or TimeoutException:
                // Rejected by the resilience pipeline: out of time, circuit open or too many requests.
                // Expected while a service is down, so not an error each time.
                _logger.LogWarning(
                    enrichedException,
                    "Request not completed: {FailureKind} [CorrelationId: {CorrelationId}]",
                    httpSendResults.FailureKind,
                    httpSendResults.CorrelationId);
                break;

            default:
                // Unexpected error
                _logger.LogError(
                    enrichedException,
                    "Unexpected error during {Operation}: {Message} [CorrelationId: {CorrelationId}]",
                    operationName,
                    enrichedException.Message,
                    httpSendResults.CorrelationId);
                break;
        }

        // Return a completed task with the modified httpSendResults
        return Task.FromResult(httpSendResults);
    }

    /// <summary>
    /// Releases resources owned by this service and writes any pending cURL command records.
    /// The injected <see cref="HttpClient"/> is not disposed; its lifetime belongs to the caller
    /// or to <see cref="IHttpClientFactory"/>.
    /// </summary>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Asynchronously releases resources owned by this service and writes any pending cURL command
    /// records without blocking. The DI container calls this when an async scope is disposed.
    /// The injected <see cref="HttpClient"/> is not disposed.
    /// </summary>
    /// <returns>A task that completes when cleanup is finished.</returns>
    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore().ConfigureAwait(false);
        Dispose(disposing: false);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases resources owned by this service.
    /// </summary>
    /// <param name="disposing">True when called from <see cref="Dispose()"/>; false from a finalizer or after async disposal.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        if (disposing)
        {
            _curlCommandSaver.Dispose();
        }

        _disposed = true;
    }

    /// <summary>
    /// Performs the asynchronous cleanup for <see cref="DisposeAsync"/>. Derived classes overriding
    /// this should call the base implementation.
    /// </summary>
    /// <returns>A task that completes when cleanup is finished.</returns>
    protected virtual async ValueTask DisposeAsyncCore()
    {
        if (_disposed)
        {
            return;
        }

        await _curlCommandSaver.DisposeAsync().ConfigureAwait(false);
        _disposed = true;
    }
}
