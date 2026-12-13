using Microsoft.Extensions.Logging;

namespace WebSpark.HttpClientUtility.Utilities.Logging;

/// <summary>
/// Provides standardized logging methods and utilities for consistent logging patterns across the library.
/// </summary>
public static class LoggingUtility
{
    private const string Redacted = "***REDACTED***";

    private static readonly object SensitiveNamesLock = new();

    // Parameter names containing any of these are redacted. Replaced as a whole, never mutated.
    private static volatile string[] _sensitiveNames =
    [
        "key", "token", "secret", "password", "pwd", "credential", "auth",
        "access", "private", "confidential", "sensitive", "appid", "app_id", "signature", "jwt",
    ];

    /// <summary>
    /// Adds query parameter names whose values must not reach logs or traces. Applies to the whole
    /// process, in addition to the built-in names.
    /// </summary>
    /// <param name="names">Names, or parts of names, matched without regard to case.</param>
    public static void AddSensitiveParameters(params string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);

        lock (SensitiveNamesLock)
        {
            _sensitiveNames = [.. _sensitiveNames
                .Concat(names.Where(static n => !string.IsNullOrWhiteSpace(n)).Select(static n => n.Trim()))
                .Distinct(StringComparer.OrdinalIgnoreCase)];
        }
    }

    /// <summary>
    /// Removes secrets from a URL: user info and the fragment are dropped, and the values of
    /// sensitive query parameters are replaced. Everything the library logs or traces passes
    /// through here.
    /// </summary>
    /// <param name="url">The absolute or relative URL.</param>
    /// <returns>The URL, safe to log.</returns>
    public static string SanitizeUrl(string url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return url;
        }

        var fragment = url.IndexOf('#', StringComparison.Ordinal);
        var withoutFragment = fragment >= 0 ? url[..fragment] : url;
        var queryStart = withoutFragment.IndexOf('?', StringComparison.Ordinal);
        var path = queryStart >= 0 ? withoutFragment[..queryStart] : withoutFragment;

        // "https://user:password@host/path" -> "https://host/path"
        var authorityStart = path.IndexOf("//", StringComparison.Ordinal);
        if (authorityStart >= 0)
        {
            authorityStart += 2;
            var authorityEnd = path.IndexOf('/', authorityStart);
            var userInfoEnd = path.LastIndexOf('@', (authorityEnd >= 0 ? authorityEnd : path.Length) - 1);
            if (userInfoEnd >= authorityStart)
            {
                path = path[..authorityStart] + path[(userInfoEnd + 1)..];
            }
        }

        if (queryStart < 0)
        {
            return path;
        }

        var query = withoutFragment[(queryStart + 1)..].Split('&').Select(static parameter =>
        {
            var equals = parameter.IndexOf('=', StringComparison.Ordinal);
            return equals >= 0 && IsSensitiveParameter(parameter[..equals])
                ? $"{parameter[..equals]}={Redacted}"
                : parameter;
        });

        return $"{path}?{string.Join('&', query)}";
    }

    private static bool IsSensitiveParameter(string name)
    {
        var decoded = Uri.UnescapeDataString(name);
        return _sensitiveNames.Any(sensitive => decoded.Contains(sensitive, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Creates a dictionary of additional properties that should be included in structured logs.
    /// </summary>
    /// <param name="correlationId">The correlation ID for request tracing.</param>
    /// <param name="operationName">The name of the operation being performed.</param>
    /// <param name="additionalProperties">Any additional properties to include.</param>
    /// <returns>A dictionary containing the properties for structured logging.</returns>
    public static Dictionary<string, object> CreateLoggingContext(
        string correlationId,
        string operationName,
        Dictionary<string, object>? additionalProperties = null)
    {
        var context = new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["Operation"] = operationName,
            ["Timestamp"] = DateTime.UtcNow
        };

        if (additionalProperties != null)
        {
            foreach (var property in additionalProperties)
            {
                context[property.Key] = property.Value;
            }
        }

        return context;
    }

    /// <summary>
    /// Logs the beginning of an HTTP request with appropriate information.
    /// </summary>
    /// <param name="logger">The logger to use.</param>
    /// <param name="method">The HTTP method being used.</param>
    /// <param name="requestUri">The request URI.</param>
    /// <param name="correlationId">The correlation ID for tracing.</param>
    public static void LogRequestStart(ILogger logger, string method, string requestUri, string correlationId)
    {
        logger.LogInformation(
            "Starting HTTP {Method} request to {RequestUri} [CorrelationId: {CorrelationId}]",
            method,
            SanitizeUrl(requestUri),
            correlationId);
    }

    /// <summary>
    /// Logs the completion of an HTTP request with appropriate information.
    /// </summary>
    /// <param name="logger">The logger to use.</param>
    /// <param name="method">The HTTP method that was used.</param>
    /// <param name="requestUri">The request URI.</param>
    /// <param name="statusCode">The status code of the response.</param>
    /// <param name="elapsedMilliseconds">The elapsed time in milliseconds.</param>
    /// <param name="correlationId">The correlation ID for tracing.</param>
    public static void LogRequestCompletion(
        ILogger logger,
        string method,
        string requestUri,
        int statusCode,
        long elapsedMilliseconds,
        string correlationId)
    {
        var level = statusCode >= 400 ? LogLevel.Warning : LogLevel.Information;

        logger.Log(
            level,
            "Completed HTTP {Method} request to {RequestUri} with status code {StatusCode} in {ElapsedMs}ms [CorrelationId: {CorrelationId}]",
            method,
            SanitizeUrl(requestUri),
            statusCode,
            elapsedMilliseconds,
            correlationId);
    }

    /// <summary>
    /// Logs an exception that occurred during an HTTP request with rich context.
    /// </summary>
    /// <param name="logger">The logger to use.</param>
    /// <param name="exception">The exception that occurred.</param>
    /// <param name="method">The HTTP method that was used.</param>
    /// <param name="requestUri">The request URI.</param>
    /// <param name="correlationId">The correlation ID for tracing.</param>
    /// <param name="additionalContext">Any additional context to include.</param>
    public static void LogRequestException(
        ILogger logger,
        Exception exception,
        string method,
        string requestUri,
        string correlationId,
        Dictionary<string, object>? additionalContext = null)
    {
        var context = CreateLoggingContext(correlationId, $"{method} {SanitizeUrl(requestUri)}", additionalContext);

        // Determine appropriate log level based on exception type
        var level = DetermineLogLevelForException(exception);

        // Create a structured log with rich context
        logger.Log(
            level,
            exception,
            "Error during HTTP {Method} request to {RequestUri}: {ErrorMessage} [CorrelationId: {CorrelationId}]",
            method,
            SanitizeUrl(requestUri),
            exception.Message,
            correlationId);
    }

    /// <summary>
    /// Determines the appropriate log level for different types of exceptions.
    /// </summary>
    /// <param name="exception">The exception to categorize.</param>
    /// <returns>The appropriate LogLevel for the exception.</returns>
    public static LogLevel DetermineLogLevelForException(Exception exception)
    {
        return exception switch
        {
            // Timeout and cancellation are expected in some scenarios
            OperationCanceledException or TaskCanceledException => LogLevel.Warning,

            // HTTP exceptions with 4xx status are client errors (warnings)
            HttpRequestException httpEx when httpEx.StatusCode.HasValue && (int)httpEx.StatusCode.Value >= 400 && (int)httpEx.StatusCode.Value < 500
                => LogLevel.Warning,

            // HTTP exceptions with 5xx status are server errors (errors)
            HttpRequestException => LogLevel.Error,

            // ArgumentExceptions are programming errors
            ArgumentException or ArgumentNullException => LogLevel.Error,

            // Authorization failures
            UnauthorizedAccessException => LogLevel.Warning,

            // Critical failures
            OutOfMemoryException or StackOverflowException => LogLevel.Critical,

            // Default to Error for unknown exceptions
            _ => LogLevel.Error
        };
    }
}
