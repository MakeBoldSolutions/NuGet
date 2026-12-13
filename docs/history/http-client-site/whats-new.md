---
layout: layouts/base.njk
title: What's new in v4
description: What changed in WebSpark.HttpClientUtility v4 for .NET 10 and .NET 11, and how to upgrade from v3.
permalink: /whats-new/
---

# What's new in v4

Version 4 targets .NET 10 and .NET 11, the two versions Microsoft supports. It makes retries safe by default, says why a request failed, and moves OpenTelemetry into its own package.

> **On 3.0.0?** Update even if you can't move to v4 yet. Version 3.0.1 fixes cached responses being shared between users, and API keys being written to logs. It supports .NET 8, 9 and 10.

## What changed, and why

We sent real requests through 3.0.0 to a test server and recorded what the server received. Each row below was a reproduced problem and is now covered by a test.

| In 3.0 | In 4.0 |
|---|---|
| A failing POST, PUT, PATCH or DELETE was sent four times. | Writes are sent once unless you opt in. |
| One host's outage opened the circuit for every host. | Each host has its own circuit. |
| An attempt that hung used up the whole timeout, so nothing was retried. | `AttemptTimeout` abandons a slow attempt and tries again. |
| A timeout came back as 408, an open circuit as 500. | 504 and 503, plus a `FailureKind` that tells a timeout from a cancellation. |
| The client timeout stopped at the headers. A body that stalled could hang. | The timeout covers the body too. |
| A retry handler you added reused the first attempt's credentials. | Authentication always runs last, on every attempt. |
| `IHttpClientService` ignored resilience and your handlers. | It uses the same client as everything else. |
| XML and form bodies were relabelled as JSON. | Your content type is kept. |
| `tokenExpiryDuration` applied to the first token only. | It applies to every token. |
| The `HttpRequestResultPollyOptions` section was ignored in apps built with `WebApplication.CreateBuilder`. | It is read. Check yours before you upgrade. |
| Registering the OpenTelemetry wrapper dropped resilience and authentication. | It wraps the service you registered. |

New in v4: `UseStandardResilience()` switches to Microsoft's standard resilience handler.

## Upgrade from v3

1. Move your app to .NET 10 or .NET 11.
2. Update the packages to 4.0.0. Keep all of them on the same version.
3. If you use tracing, add the new package. The types and namespace are the same, so your code compiles as it is.

```bash
dotnet add package WebSpark.HttpClientUtility.OpenTelemetry
```

Then check this list:

| Change | What to do |
|---|---|
| Writes are not retried. | Set `ResilienceOptions.RetryUnsafeHttpMethods = true` only if repeating them is safe. |
| Requests with credentials are not cached. | Set `CachePartitionKey` to the user or tenant. |
| Status codes for failures changed: timeout 408 → 504, open circuit 500 → 503, failed connection 500 → 503. | Compare `FailureKind` instead of the status code. |
| The timeout (100 seconds by default) includes reading the body. | Raise it for large downloads: `client.ConfigureHttpClient(c => c.Timeout = ...)`. |
| Your handlers run before authentication. | A handler that reads the `Authorization` header, for example to sign a request, no longer sees it. Set the header through an `IAuthenticationProvider` that does both. |
| `IHttpClientService` uses the client named `WebSparkHttpClient`. | Move configuration for the `HttpClientService` client into `AddHttpClientUtility(options, client => ...)`. |
| `AddHttpClientUtilityWithCaching(minutes)` lost its argument, which never did anything. | Set `CacheDurationMinutes` on each request. |
| `HttpRequestResult.Retries` is gone. It never did anything. | Use `ResilienceOptions.MaxRetryAttempts`. `RequestContext["RetryCount"]` reports retries made. |
| Curl commands are captured only when `CsvOutputFolder` is set. | Set it if you rely on the files. |
| Span tags use current names: `url.full`, `http.request.method`, `http.response.status_code`. | Update dashboards that query `http.url`, `http.method` or `http.status_code`. |
| An empty 204 or HEAD response is a success with no error. | Remove any workaround. |

The full list is in the [changelog](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/main/CHANGELOG.md). Coming from 2.x? Read the [3.0.0 entry](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/main/CHANGELOG.md#300---2026-12-02) first.

## Why .NET 8 and 9 were dropped

Microsoft's support for both ended on November 10, 2026. A library that still targets them can't promise security fixes for what it depends on. Version 3.0.1 stays available for apps that need more time.

## What did not change

- `HttpRequestResult<T>`, `IHttpRequestResultService` and the one-line `AddHttpClientUtility()`.
- Failures are values on the result, not exceptions.
- Newtonsoft.Json is still available through `UseNewtonsoftJson`.

<div class="cta-buttons">
  <a href="{{ '/getting-started/' | url }}" class="button primary">Get started</a>
  <a href="{{ '/guidance/' | url }}" class="button secondary">HttpClient guidance for .NET 10 and 11</a>
</div>
