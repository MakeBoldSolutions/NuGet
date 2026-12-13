namespace WebSpark.HttpClientUtility.RequestResult;

/// <summary>
/// Represents resilience options for retry and circuit breaker behavior.
/// </summary>
/// <remarks>
/// Configuration can be provided through the <c>HttpRequestResultPollyOptions</c> section.
/// For backward compatibility with legacy configuration, the following alias keys are also supported:
/// <list type="bullet">
/// <item><description><c>RetryDelaySeconds</c> as an alternative to <c>RetryDelay</c></description></item>
/// <item><description><c>CircuitBreakerDurationSeconds</c> as an alternative to <c>CircuitBreakerDuration</c></description></item>
/// </list>
/// </remarks>
public class HttpRequestResultPollyOptions
{
    /// <summary>
    /// Gets or sets the maximum number of retry attempts. Zero disables retries.
    /// </summary>
    public int MaxRetryAttempts { get; set; }

    /// <summary>
    /// Gets or sets the base delay before the first retry. Later retries back off exponentially,
    /// with jitter.
    /// </summary>
    public TimeSpan RetryDelay { get; set; }

    /// <summary>
    /// Gets or sets how many requests in a 30-second window must all fail before the circuit
    /// opens. Values below 2 are treated as 2.
    /// </summary>
    public int CircuitBreakerThreshold { get; set; }

    /// <summary>
    /// Gets or sets how long the circuit stays open. Values below 500 ms are treated as 500 ms.
    /// </summary>
    public TimeSpan CircuitBreakerDuration { get; set; }

    /// <summary>
    /// Gets or sets whether POST, PUT, PATCH, DELETE and CONNECT requests are retried. Default is
    /// false: the server may have applied a request whose response was lost, so replaying it can
    /// duplicate the effect. Enable it only when the API makes replay safe, for example with
    /// idempotency keys.
    /// </summary>
    public bool RetryUnsafeHttpMethods { get; set; }

    /// <summary>
    /// Gets or sets the time each attempt has to return response headers. A slower attempt is
    /// abandoned and, if the method may be retried, sent again. Null (the default) means no limit per
    /// attempt, or 10 seconds with <see cref="HttpClientUtilityOptions.UseStandardResilience"/>.
    /// </summary>
    public TimeSpan? AttemptTimeout { get; set; }
}
