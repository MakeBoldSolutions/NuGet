---
layout: "layouts/doc.njk"
title: "Getting started"
description: "From install to your first request with WebSpark.HttpClientUtility on .NET 10 or .NET 11."
package: "http-client"
section: "guide"
permalink: "/packages/http-client/getting-started/"
tags: ["docs"]
source: "docs/site/content/packages/http-client/getting-started.md"
---

Install the package, register it in one line, and send your first request. You need .NET 10 or .NET 11.

## Install

```bash
dotnet add package WebSpark.HttpClientUtility
```

Add the companion packages only if you need them:

| Package | Adds |
|---|---|
| `WebSpark.HttpClientUtility.OpenTelemetry` | Tracing and exporters |
| `WebSpark.HttpClientUtility.Crawler` | A site crawler |
| `WebSpark.HttpClientUtility.Testing` | A fake network for your tests |

## Register and send

```csharp
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.RequestResult;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClientUtility();
var app = builder.Build();

app.MapGet("/weather/{city}", async (string city, IHttpRequestResultService http, CancellationToken ct) =>
{
    var request = new HttpRequestResult<WeatherData>
    {
        RequestPath = $"https://api.example.com/weather/{Uri.EscapeDataString(city)}"
    };

    var result = await http.HttpSendRequestResultAsync(request, ct: ct);

    return result.IsSuccessStatusCode
        ? Results.Ok(result.ResponseResults)
        : Results.Problem($"The weather service failed: {result.FailureKind}");
});

app.Run();

public record WeatherData(string City, double Temperature);
```

`RequestMethod` defaults to GET. The same request object comes back with the response on it, so create a new one for each call. Failures are reported on the result, not thrown.

## Turn on features

Everything is off until you ask for it.

```csharp
builder.Services.AddHttpClientUtility(options =>
{
    options.EnableCaching = true;
    options.EnableResilience = true;
    options.EnableTelemetry = true;
});
```

### Retries and circuit breaker

```csharp
builder.Services.AddHttpClientUtility(options =>
{
    options.EnableResilience = true;
    options.ResilienceOptions.MaxRetryAttempts = 3;
    options.ResilienceOptions.RetryDelay = TimeSpan.FromSeconds(1);
    options.ResilienceOptions.AttemptTimeout = TimeSpan.FromSeconds(5);
});
```

GET, HEAD, OPTIONS and TRACE are retried. POST, PUT, PATCH and DELETE are sent once, because a server may have acted on a request whose response you never saw. If your API accepts idempotency keys, set `RetryUnsafeHttpMethods = true`.

Set `AttemptTimeout` too. Without it, one attempt that hangs uses up the whole timeout and nothing is retried.

To use Microsoft's standard resilience handler instead:

```csharp
builder.Services.AddHttpClientUtility(options => options.UseStandardResilience());
```

### Caching

Turn caching on, then opt in request by request:

```csharp
var request = new HttpRequestResult<Product>
{
    RequestPath = "https://api.example.com/products/42",
    CacheDurationMinutes = 10
};
```

A request that carries credentials is not cached, because its response may belong to one user. To cache it, say whose it is:

```csharp
var request = new HttpRequestResult<Product>
{
    RequestPath = "https://api.example.com/me/favourite-product",
    AuthenticationProvider = userAuthentication,
    CacheDurationMinutes = 5,
    CachePartitionKey = userId
};
```

### Timeout

One timeout covers the whole call: every attempt, the waits between them, and reading the body. The default is 100 seconds.

```csharp
builder.Services.AddHttpClientUtility(
    options => options.EnableResilience = true,
    client => client.ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(30)));
```

### OpenTelemetry

```bash
dotnet add package WebSpark.HttpClientUtility.OpenTelemetry
```

```csharp
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.OpenTelemetry;

builder.Services.AddHttpClientUtility();
builder.Services.AddWebSparkHttpRequestResultServiceWithOpenTelemetry();
builder.Services.AddWebSparkOpenTelemetry(tracing => tracing.AddOtlpExporter());
builder.Services.AddOpenTelemetry().ConfigureResource(resource => resource.AddService("my-app"));
```

## Send data

```csharp
using System.Text;
using System.Text.Json;

var request = new HttpRequestResult<Product>
{
    RequestPath = "https://api.example.com/products",
    RequestMethod = HttpMethod.Post,
    RequestBody = new StringContent(
        JsonSerializer.Serialize(new { Name = "Widget" }),
        Encoding.UTF8,
        "application/json")
};

var result = await http.HttpSendRequestResultAsync(request);
```

## Add headers and credentials

```csharp
using WebSpark.HttpClientUtility.Authentication;

var request = new HttpRequestResult<Product>
{
    RequestPath = "https://api.example.com/products/42",
    RequestHeaders = new Dictionary<string, string> { ["X-Tenant"] = "contoso" },
    AuthenticationProvider = new BearerTokenAuthenticationProvider(
        token,
        loggerFactory.CreateLogger<BearerTokenAuthenticationProvider>())
};
```

## Handle the result

```csharp
var result = await http.HttpSendRequestResultAsync(request);

if (result.IsSuccessStatusCode)
{
    logger.LogInformation("Took {Duration} ms", result.RequestDurationMilliseconds);
}
else
{
    logger.LogWarning(
        "Failed: {Kind}, status {Status}, correlation {CorrelationId}: {Errors}",
        result.FailureKind,
        (int)result.StatusCode,
        result.CorrelationId,
        string.Join("; ", result.ErrorList));
}
```

`FailureKind` says what went wrong. The status code alone can't: a 503 might come from the server, from an open circuit, or from a connection that was never made. See the [full list](/packages/http-client/api-reference/#failure-kinds).

## Test your code

```bash
dotnet add package WebSpark.HttpClientUtility.Testing
```

```csharp
using System.Net;
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.Testing;
using WebSpark.HttpClientUtility.Testing.Fakes;

var network = new FakeHttpResponseHandler();
network.ForRequest("/products/42")
    .RespondWith(HttpStatusCode.ServiceUnavailable)
    .ThenOnNextRequest()
    .RespondWith(HttpStatusCode.OK, new Product(42, "Widget"));

var services = new ServiceCollection();
services.AddLogging();
services.AddHttpClientUtility(options => options.EnableResilience = true);
services.UseFakeHttpResponseHandler(network);
```

Only the network is fake. Retries, authentication and caching run as they do in production, so this test proves the retry works.

<div class="cta-buttons">
  <a href="/packages/http-client/examples/" class="button primary">See examples</a>
  <a href="/packages/http-client/guidance/" class="button secondary">HttpClient guidance</a>
</div>
