namespace WebSpark.HttpClientUtility.RequestResult;

/// <summary>
/// Why a request did not produce a usable result. The status code alone cannot say: a 503 may have
/// come from the server, from an open circuit, or from a connection that was never made.
/// </summary>
public enum HttpFailureKind
{
    /// <summary>The request succeeded, or has not been sent.</summary>
    None = 0,

    /// <summary>The server answered with a status outside 200-299.</summary>
    HttpStatus,

    /// <summary>The caller's cancellation token was cancelled.</summary>
    Canceled,

    /// <summary>An attempt, or the whole request, ran out of time. Reported as 504.</summary>
    Timeout,

    /// <summary>The circuit breaker is open, so the request was not sent. Reported as 503.</summary>
    CircuitOpen,

    /// <summary>The resilience pipeline's rate limiter rejected the request. Reported as 503.</summary>
    RateLimited,

    /// <summary>The server was not reached, or the connection was lost. Reported as 503.</summary>
    Connection,

    /// <summary>The server answered with success, but the body could not be read as the requested type.</summary>
    InvalidResponse,

    /// <summary>The request itself is invalid, for example an empty or malformed URL. Reported as 400.</summary>
    InvalidRequest,

    /// <summary>Anything else; see <see cref="HttpRequestResultBase.ErrorList"/>.</summary>
    Unexpected,
}
