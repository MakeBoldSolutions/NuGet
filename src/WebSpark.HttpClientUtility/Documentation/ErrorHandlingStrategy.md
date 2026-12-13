# Error handling and logging

Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com). Part of [MakeBoldSolutions/NuGet](https://github.com/MakeBoldSolutions/NuGet).

How the library reports failures and what it logs. Read this before changing either.

## Failures are values

`IHttpRequestResultService` does not throw for network errors, timeouts or bad responses. It returns the result with three things set:

- `FailureKind`: why it failed
- `StatusCode`: the server's status, or the nearest match for a local failure
- `ErrorList`: messages, with URLs redacted

| Cause | `FailureKind` | Status | Log level |
|---|---|---|---|
| The server answered 4xx or 5xx | `HttpStatus` | the server's | Warning |
| The caller's token was cancelled | `Canceled` | 408 | Warning |
| An attempt or the whole call ran out of time | `Timeout` | 504 | Warning |
| The circuit for the host is open | `CircuitOpen` | 503 | Warning |
| The resilience pipeline's limiter said no | `RateLimited` | 503 | Warning |
| No connection, or it was lost | `Connection` | 503 | Error |
| Success status, but the body is not a `T` | `InvalidResponse` | the server's | Warning |
| Bad URL or argument | `InvalidRequest` | 400 | Error |
| Anything else | `Unexpected` | 500 | Error |

`ErrorHandlingUtility.DetermineFailureKind` and `DetermineStatusCodeForException` hold the mapping. Change them together.

Two rules keep failures honest:

- Catch only what you can handle. `StreamingHelper` catches `JsonException` and nothing else, so a connection lost while reading the body is a failure and not an empty success.
- Tell cancellation from a timeout by looking at the caller's token. Both arrive as `OperationCanceledException`.

## Transient failures

Retries and the circuit breaker are in the `HttpClient` pipeline, not here. By the time a failure reaches the result, the retries are over. `RequestContext["RetryCount"]` says how many there were.

## Logging

- Every message about a request has its correlation ID.
- Every URL goes through `LoggingUtility.SanitizeUrl` before it is logged, traced, saved or added to an error. Never log `RequestPath`; use `SafeRequestPath`.
- Bodies may hold personal data. A request body is logged only at Debug level and only when the request sets `IsDebugEnabled`; a response body only at Debug level, shortened, when it cannot be parsed.
- Headers are never logged.

## Tests

`DataProtectionTests` sends secrets through the library and checks that none reach a log or a span. `ResiliencePipelineTests` checks each failure kind. Both use a real `HttpClient` with only the network replaced.
