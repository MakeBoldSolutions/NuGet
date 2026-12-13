---
layout: "layouts/doc.njk"
title: "Features"
description: "What WebSpark.HttpClientUtility does, from one-line setup to safe retries, caching, tracing, batch runs and crawling."
package: "http-client"
section: "guide"
permalink: "/packages/http-client/features/"
tags: ["docs"]
source: "docs/site/content/packages/http-client/features.md"
---

What the library does, and the code that turns each feature on.

## Resilience

```csharp
services.AddHttpClientUtility(options =>
{
    options.EnableResilience = true;
    options.ResilienceOptions.AttemptTimeout = TimeSpan.FromSeconds(5);
});
```

Retries and the circuit breaker run inside `HttpClient`, on Microsoft.Extensions.Http.Resilience, so they see every real response.

- **Safe by default.** Only GET, HEAD, OPTIONS and TRACE are retried. Set `RetryUnsafeHttpMethods` if your API makes repeated writes safe.
- **What is retried.** 5xx, 408, 429, network errors and attempt timeouts, with exponential backoff and jitter. A `Retry-After` header takes precedence.
- **One circuit per host.** An outage at one API does not block calls to another.
- **Fresh credentials.** Authentication runs inside the retry, so each attempt sends a current token.

| Option | Default | Meaning |
|---|---|---|
| `MaxRetryAttempts` | 3 | Retries after the first attempt; 0 turns retries off |
| `RetryDelay` | 1 second | Base delay, which grows exponentially |
| `RetryUnsafeHttpMethods` | `false` | Also retry POST, PUT, PATCH, DELETE and CONNECT |
| `AttemptTimeout` | none | Time each attempt has to return headers |
| `CircuitBreakerThreshold` | 5 | Calls in 30 seconds that must all fail to open the circuit (minimum 2) |
| `CircuitBreakerDuration` | 30 seconds | How long the circuit stays open (minimum 500 ms) |

### Microsoft's standard handler

```csharp
services.AddHttpClientUtility(options =>
{
    options.ResilienceOptions.MaxRetryAttempts = 2;
    options.UseStandardResilience(standard =>
        standard.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(20));
});
```

This replaces the built-in pipeline with `AddStandardResilienceHandler`, which adds a concurrency limiter, a 30-second total timeout and a 10-second attempt timeout. The library keeps writes unretried here too. Microsoft's own default retries every method.

## Failures you can act on

```csharp
var message = result.FailureKind switch
{
    HttpFailureKind.None => "OK",
    HttpFailureKind.Timeout => "Too slow. Try again later.",
    HttpFailureKind.CircuitOpen or HttpFailureKind.Connection => "The service is down.",
    HttpFailureKind.Canceled => "You cancelled the request.",
    _ => $"Failed with status {(int)result.StatusCode}."
};
```

Requests don't throw for network errors, timeouts or bad responses. The result carries `FailureKind`, `StatusCode` and `ErrorList`.

## Response caching

```csharp
services.AddHttpClientUtility(options => options.EnableCaching = true);

var request = new HttpRequestResult<Product>
{
    RequestPath = "https://api.example.com/products/42",
    CacheDurationMinutes = 10
};
```

- **Opt in per request** with `CacheDurationMinutes`. The default is 0, which means no caching.
- **Only successful GET and HEAD responses** are stored.
- **Credentials keep a response private.** A request with an `AuthenticationProvider` or a credential header is not cached unless you set `CachePartitionKey` to the user or tenant it belongs to.
- **One call for many callers.** Concurrent misses for the same key share one request.
- **Two tiers.** Register an `IDistributedCache`, such as Redis, and `HybridCache` uses it as well.

## Private logs

URLs are redacted everywhere the library writes them: logs, error messages, spans and saved curl commands. Common names such as `api_key`, `appid`, `token` and `sig` are covered. Add your own:

```csharp
services.AddHttpClientUtility(options =>
{
    options.SensitiveQueryParameters.Add("member_number");
});
```

Response bodies are logged only at Debug level, and only when they can't be parsed.

## Tracing

Tracing is in the `WebSpark.HttpClientUtility.OpenTelemetry` package, so apps that don't use it don't carry its dependencies.

```csharp
using OpenTelemetry.Trace;
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.OpenTelemetry;

services.AddHttpClientUtility();
services.AddWebSparkHttpRequestResultServiceWithOpenTelemetry();
services.AddWebSparkOpenTelemetry(tracing => tracing.AddOtlpExporter());
```

You get one span for the whole operation and a child span for each attempt, named by the current [HTTP semantic conventions](https://opentelemetry.io/docs/specs/semconv/http/http-spans/). For metrics, subscribe to .NET's built-in `System.Net.Http` meter.

## Authentication

```csharp
using WebSpark.HttpClientUtility.Authentication;

// The callback runs when the token has expired
var bearer = new BearerTokenAuthenticationProvider(
    async ct => await GetTokenAsync(ct),
    loggerFactory.CreateLogger<BearerTokenAuthenticationProvider>(),
    tokenExpiryDuration: TimeSpan.FromMinutes(10));

var basic = new BasicAuthenticationProvider(
    "user", password, loggerFactory.CreateLogger<BasicAuthenticationProvider>());

var apiKey = new ApiKeyAuthenticationProvider(
    key, "X-API-Key", loggerFactory.CreateLogger<ApiKeyAuthenticationProvider>());
```

Set one as `AuthenticationProvider` on a request. It applies to that request only, so two users never share credentials.

## Your own handlers

```csharp
services.AddTransient<TenantHandler>();
services.AddHttpClientUtility(
    options => options.EnableResilience = true,
    client => client.AddHttpMessageHandler<TenantHandler>());
```

Your handlers run once per attempt. Both `IHttpRequestResultService` and `IHttpClientService` use this client.

<h2 id="large-responses">Large responses</h2>

Responses over `HttpClient:StreamingThreshold` (default 10 MB) are deserialized straight from the network stream. In our measurement of a JSON array with 150,000 rows, streaming allocated 33 MB per request and buffering allocated 66 MB, in about the same time. Lower the threshold if you read many mid-sized responses:

```json
{
  "HttpClient": { "StreamingThreshold": 1048576 }
}
```

## Batch runs

```csharp
using WebSpark.HttpClientUtility.BatchExecution;

services.AddHttpClientUtility(options => options.EnableBatchExecution = true);

var run = await batchService.ExecuteAsync(configuration, progress: progress, ct: ct);
Console.WriteLine($"P95: {run.Statistics.P95Milliseconds} ms");
```

Runs every combination of environment, user, request and iteration with a concurrency limit, and reports progress and P50, P95 and P99 timings. See the [batch example](/packages/http-client/examples/#batch-run).

## Site crawler

```csharp
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.Crawler;

services.AddHttpClientUtility();
services.AddHttpClientCrawler();
```

In the `WebSpark.HttpClientUtility.Crawler` package. It honours robots.txt, reads sitemaps, limits depth and pages, and reports progress over SignalR. See [crawler scenarios](/packages/http-client/examples/crawler-harvested-scenarios/).

## Smaller tools

- **Trimming and Native AOT:** pass a `JsonTypeInfo<T>` and responses are read and cached without reflection.
- **Curl capture:** set `CsvOutputFolder` in configuration to save each request as a redacted curl command. It is off otherwise.
- **Fire and forget:** `FireAndForgetUtility` logs the failure of a task you don't await.

## The pipeline

```text
IHttpRequestResultService
  Telemetry         times everything inside it
  Cache             HybridCache; a hit never touches the network
  Base service      builds the request, reads the response
    HttpClient "WebSparkHttpClient"
      Resilience        one pipeline per host
      Your handlers     once per attempt
      Authentication    always last, so every attempt has current credentials
      Network
```

## Supported .NET versions

| Version | Package target |
|---|---|
| .NET 11 | net11.0 |
| .NET 10 | net10.0 |

Applications on earlier frameworks must upgrade before adopting the current suite. See [installation and compatibility](/getting-started/) for all package targets.

<div class="cta-buttons">
  <a href="/packages/http-client/getting-started/" class="button primary">Get started</a>
  <a href="/packages/http-client/examples/" class="button secondary">See examples</a>
</div>
