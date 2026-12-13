---
layout: "layouts/doc.njk"
title: "API reference"
description: "Common HTTP APIs, their configuration and complete generated type/member reference."
package: "http-client"
section: "guide"
permalink: "/packages/http-client/api-reference/"
tags: ["docs"]
source: "docs/site/content/packages/http-client/api-reference.md"
---

This guide explains the APIs used day to day. The [complete generated HTTP API reference](/api/http-client/) lists exported types and declared public members from the current compiled suite.

## Registration

Namespace `WebSpark.HttpClientUtility`. All methods extend `IServiceCollection`.

| Method | Turns on |
|---|---|
| `AddHttpClientUtility()` | The base service, with telemetry logging |
| `AddHttpClientUtility(options => ...)` | What you choose |
| `AddHttpClientUtility(options => ..., client => ...)` | What you choose, plus access to the `IHttpClientBuilder` |
| `AddHttpClientUtilityWithCaching()` | Caching |
| `AddHttpClientUtilityWithResilience(maxRetries = 3, retryDelaySeconds = 1)` | Retries and circuit breaker |
| `AddHttpClientUtilityWithAllFeatures()` | Caching, resilience and telemetry |

The named client is `ServiceCollectionExtensions.HttpClientName`, which is `"WebSparkHttpClient"`.

### HttpClientUtilityOptions

| Member | Default | Meaning |
|---|---|---|
| `EnableCaching` | `false` | Allow requests to opt in to caching |
| `EnableResilience` | `false` | Retries and circuit breaker |
| `ResilienceOptions` | | See below |
| `UseStandardResilience(configure)` | | Use Microsoft's standard handler instead |
| `EnableTelemetry` | `true` | Log the duration of each request |
| `EnableBatchExecution` | `false` | Register `IBatchExecutionService` |
| `UseNewtonsoftJson` | `false` | Use Newtonsoft.Json for `IStringConverter` |
| `SensitiveQueryParameters` | empty | More query parameter names to redact |

### HttpRequestResultPollyOptions

Set these in code through `ResilienceOptions`, or in the `HttpRequestResultPollyOptions` configuration section. Code wins.

| Property | Type | Default |
|---|---|---|
| `MaxRetryAttempts` | `int` | 3 |
| `RetryDelay` | `TimeSpan` | 1 second |
| `RetryUnsafeHttpMethods` | `bool` | `false` |
| `AttemptTimeout` | `TimeSpan?` | none |
| `CircuitBreakerThreshold` | `int` | 5 |
| `CircuitBreakerDuration` | `TimeSpan` | 30 seconds |

```json
{
  "HttpRequestResultPollyOptions": {
    "MaxRetryAttempts": 3,
    "RetryDelay": "00:00:01",
    "AttemptTimeout": "00:00:05",
    "CircuitBreakerThreshold": 5,
    "CircuitBreakerDuration": "00:00:30"
  }
}
```

`RetryDelaySeconds` and `CircuitBreakerDurationSeconds` are accepted as alternatives.

## Requests and results

Namespace `WebSpark.HttpClientUtility.RequestResult`.

### IHttpRequestResultService

```csharp
Task<HttpRequestResult<T>> HttpSendRequestResultAsync<T>(
    HttpRequestResult<T> httpSendResults,
    [CallerMemberName] string memberName = "",
    [CallerFilePath] string filePath = "",
    [CallerLineNumber] int lineNumber = 0,
    CancellationToken ct = default);
```

The compiler fills in the caller parameters, so pass the token by name: `HttpSendRequestResultAsync(request, ct: ct)`.

For trimmed and Native AOT apps, use the overload that takes `JsonTypeInfo<T>` as its second argument.

### HttpRequestResult&lt;T&gt;

What you set:

| Property | Type | Notes |
|---|---|---|
| `RequestPath` | `string` | Absolute URL |
| `RequestMethod` | `HttpMethod` | Default GET |
| `RequestHeaders` | `Dictionary<string, string>?` | |
| `RequestBody` | `StringContent?` | Your content type is kept; sent as JSON if you don't set one |
| `AuthenticationProvider` | `IAuthenticationProvider?` | Applied on every attempt |
| `CacheDurationMinutes` | `int` | Default 0, not cached |
| `CachePartitionKey` | `string?` | User or tenant a credentialed response belongs to |
| `CorrelationId` | `string` | Generated; set it to continue an existing one |

What you read:

| Property | Type | Notes |
|---|---|---|
| `ResponseResults` | `T?` | The deserialized body |
| `IsSuccessStatusCode` | `bool` | Status 200 to 299 |
| `StatusCode` | `HttpStatusCode` | From the server, or the nearest match for a local failure |
| `FailureKind` | `HttpFailureKind` | Why it failed |
| `ErrorList` | `List<string>` | Messages, with URLs redacted |
| `RequestDurationMilliseconds` | `long` | |
| `CompletionDate` | `DateTime?` | UTC |
| `RequestContext` | `Dictionary<string, object>` | `RetryCount` if it was retried, `CacheHit` if caching applied |

<h3 id="failure-kinds">Failure kinds</h3>

| `HttpFailureKind` | Status code | Meaning |
|---|---|---|
| `None` | | Succeeded, or not sent yet |
| `HttpStatus` | the server's | The server answered with an error |
| `Canceled` | 408 | Your cancellation token was cancelled |
| `Timeout` | 504 | An attempt or the whole call ran out of time |
| `CircuitOpen` | 503 | Not sent, because the circuit for that host is open |
| `RateLimited` | 503 | Not sent, because the concurrency limiter rejected it |
| `Connection` | 503 | Could not connect, or the connection was lost |
| `InvalidResponse` | the server's | A success status, but the body could not be read as `T` |
| `InvalidRequest` | 400 | For example, an empty or malformed URL |
| `Unexpected` | 500 | Anything else |

Use `FailureKind` rather than `StatusCode` to decide what to do: only the first tells a server's 503 from an open circuit. For `InvalidResponse`, `IsSuccessStatusCode` is still true, because the server did report success.

## IHttpClientService

Namespace `WebSpark.HttpClientUtility.ClientService`. Verb-style calls through the same client, for code that doesn't need per-request caching or authentication.

```csharp
Task<HttpResponseContent<T>> GetAsync<T>(Uri requestUri, CancellationToken cancellationToken);
Task<HttpResponseContent<TResult>> PostAsync<T, TResult>(Uri requestUri, T payload, CancellationToken cancellationToken = default);
Task<HttpResponseContent<TResult>> PutAsync<T, TResult>(Uri requestUri, T payload, CancellationToken cancellationToken = default);
Task<HttpResponseContent<TResult>> DeleteAsync<TResult>(Uri requestUri, CancellationToken cancellationToken = default);
HttpClient CreateConfiguredClient();
```

`HttpResponseContent<T>` has `IsSuccess`, `Content`, `StatusCode` and `ErrorMessage`.

## Authentication

Namespace `WebSpark.HttpClientUtility.Authentication`.

| Provider | Sends |
|---|---|
| `BearerTokenAuthenticationProvider(token, logger)` | A fixed bearer token |
| `BearerTokenAuthenticationProvider(callback, logger, initialToken, tokenExpiryDuration)` | A bearer token, refreshed by the callback when it expires (default 55 minutes) |
| `BasicAuthenticationProvider(username, password, logger)` | Basic credentials |
| `ApiKeyAuthenticationProvider(apiKey, headerName, logger, headerValuePrefix)` | A key in the header you name |

Write your own by implementing `IAuthenticationProvider`:

```csharp
public interface IAuthenticationProvider
{
    string ProviderName { get; }
    bool IsValid { get; }
    Task AddAuthenticationAsync(Dictionary<string, string> headers, CancellationToken cancellationToken = default);
    Task ValidateAsync(CancellationToken cancellationToken = default);
    Task RefreshAsync(CancellationToken cancellationToken = default);
}
```

`RefreshAsync` is called when `IsValid` is false.

## Batch runs

Namespace `WebSpark.HttpClientUtility.BatchExecution`. Turn on with `EnableBatchExecution`.

```csharp
Task<BatchExecutionResult> ExecuteAsync(
    BatchExecutionConfiguration configuration,
    IBatchExecutionResultSink? resultSink = null,
    IProgress<BatchProgress>? progress = null,
    CancellationToken ct = default);
```

| Type | Holds |
|---|---|
| `BatchExecutionConfiguration` | `Environments`, `Users`, `Requests`, `Iterations`, `MaxConcurrency`, `RunId` |
| `BatchEnvironment` | `Name`, `BaseUrl`, `DefaultHeaders` |
| `BatchUserContext` | `UserId`, `Properties` for templates |
| `BatchRequestDefinition` | `Name`, `Method`, `PathTemplate`, `BodyTemplate`, `Headers`, `ContentType` |
| `BatchExecutionResult` | `Results`, `Statistics`, `TotalPlannedCount`, `CompletedCount`, `WasCancelled` |
| `BatchExecutionStatistics` | Counts, P50, P95 and P99, and totals by method, environment, user and status |
| `IBatchExecutionResultSink` | `OnResultAsync`, called as each request finishes |

## Utilities

| Type | Use |
|---|---|
| `QueryStringParametersList` | `Add(key, value)`, then `GetQueryStringPostfix()` |
| `FireAndForgetUtility` | `SafeFireAndForget(task, name)` logs the failure of a task you don't await |
| `LoggingUtility` | `SanitizeUrl(url)` redacts a URL for your own logs |
| `HttpClientConcurrentProcessor` | Sends many requests with a concurrency limit |

## OpenTelemetry package

`WebSpark.HttpClientUtility.OpenTelemetry`, with a namespace of the same name.

| Method | Does |
|---|---|
| `AddWebSparkHttpRequestResultServiceWithOpenTelemetry()` | Adds a span around `IHttpRequestResultService`. Call it after `AddHttpClientUtility`. |
| `AddWebSparkHttpClientServiceWithOpenTelemetry()` | The same for `IHttpClientService` |
| `AddWebSparkOpenTelemetry(configureTracing)` | Subscribes to the library's sources and `HttpClient` |
| `AddWebSparkOpenTelemetryWithExporters(environment, otlpEndpoint)` | The same, with a console exporter in development and OTLP if you give an endpoint |

## Testing package

`WebSpark.HttpClientUtility.Testing`.

| Member | Does |
|---|---|
| `services.UseFakeHttpResponseHandler(handler)` | Replaces the network for the library's client |
| `handler.ForRequest(path or predicate)` | Starts a rule |
| `.RespondWith(status, data)`, `.WithHeader(...)`, `.WithDelay(...)`, `.ThenOnNextRequest()` | Describe the response, and what comes next |
| `handler.VerifyRequestCount(path, Times.Exactly(2))` | Checks the calls made |
| `handler.VerifyRequest(...)`, `handler.VerifyHeader(...)`, `handler.Requests` | Check what was sent |

## Crawler package

`WebSpark.HttpClientUtility.Crawler`. Register with `AddHttpClientCrawler()` and inject `ISiteCrawler`.

```csharp
Task<CrawlDomainViewModel> CrawlAsync(string startUrl, CrawlerOptions options, CancellationToken ct = default);
```

| `CrawlerOptions` | Default |
|---|---|
| `MaxPages` | 500 |
| `MaxDepth` | 3 |
| `RequestDelayMs` | 200 |
| `MaxConcurrentRequests` | 3 |
| `TimeoutSeconds` | 30 |
| `UserAgent` | `HttpClientCrawler/1.0` |
| `RespectRobotsTxt` | `true` |
| `DiscoverFromSitemapAndRss` | `true` |
| `FollowExternalLinks` | `false` |
| `IncludePatterns`, `ExcludePatterns` | none |

<div class="cta-buttons">
  <a href="/packages/http-client/examples/" class="button primary">See examples</a>
  <a href="https://github.com/MakeBoldSolutions/NuGet" class="button secondary">View the source</a>
</div>
