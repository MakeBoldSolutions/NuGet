# WebSpark.HttpClientUtility

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Send HTTP requests with retries, authentication, response caching and structured results.

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.HttpClientUtility.svg)](https://www.nuget.org/packages/WebSpark.HttpClientUtility/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.HttpClientUtility/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/http-client/) | [API reference](https://nuget.makeboldspark.com/api/http-client/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/http/)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.HttpClientUtility) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [MakeBoldSpark package suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.9.0**. Install only the packages your application needs.
<!-- package-branding:end -->

**HttpClient for .NET 10 and .NET 11 with safe retries, response caching, clear failures and tracing, set up in one line.**

[Documentation](https://nuget.makeboldspark.com/packages/http-client/) · [Live demo](https://demo.makeboldspark.com/http/) · [Upgrade from v3](#upgrade-from-v3) · [Changelog](https://github.com/MakeBoldSolutions/NuGet/blob/main/docs/history/WebSpark.HttpClientUtility-CHANGELOG.md)

## Install

```bash
dotnet add package WebSpark.HttpClientUtility --version 5.9.0
```

## Quick start

```csharp
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.RequestResult;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClientUtility(options =>
{
    options.EnableResilience = true;
    options.EnableCaching = true;
});
var app = builder.Build();

app.MapGet("/weather/{city}", async (string city, IHttpRequestResultService http, CancellationToken ct) =>
{
    var result = await http.HttpSendRequestResultAsync(new HttpRequestResult<WeatherData>
    {
        RequestPath = $"https://api.example.com/weather/{Uri.EscapeDataString(city)}",
        CacheDurationMinutes = 10
    }, ct: ct);

    return result.IsSuccessStatusCode
        ? Results.Ok(result.ResponseResults)
        : Results.Problem($"The weather service failed: {result.FailureKind}");
});

app.Run();

public record WeatherData(string City, double Temperature);
```

## Packages

Use the same version of each.

| Package | Use it for |
|---|---|
| [WebSpark.HttpClientUtility](https://www.nuget.org/packages/WebSpark.HttpClientUtility/) | Requests, resilience, caching, authentication, batch runs |
| WebSpark.HttpClientUtility.OpenTelemetry | Tracing and exporters (its own package since 4.0) |
| [WebSpark.HttpClientUtility.Testing](https://www.nuget.org/packages/WebSpark.HttpClientUtility.Testing/) | A fake network, so your tests run the real pipeline |
| [WebSpark.HttpClientUtility.Crawler](https://www.nuget.org/packages/WebSpark.HttpClientUtility.Crawler/) | Crawling sites, with robots.txt and live progress |

## What it does for you

- **Retries only what is safe.** GET, HEAD, OPTIONS and TRACE are retried with backoff and jitter. Writes are sent once unless you opt in.
- **Contains outages.** Each host has its own circuit breaker.
- **Covers the whole call with the timeout**, including reading the body, and can time out one slow attempt and try again.
- **Says what went wrong.** `FailureKind` tells a timeout from a cancellation, an open circuit or a server error. Nothing is thrown for a failed request.
- **Keeps private responses private.** Requests with credentials aren't cached unless you say whose they are.
- **Keeps secrets out of logs.** URLs are redacted in logs, errors and traces.
- **Sends current credentials** on every retry.

### When something else fits better

- You want typed interfaces generated from your API: use [Refit](https://github.com/reactiveui/refit).
- You only need retries: `AddHttpClient().AddStandardResilienceHandler()` may be enough. Our [HttpClient guidance](https://nuget.makeboldspark.com/packages/http-client/guidance/) shows how to set it up safely.
- You are on .NET 8 or 9: use version 3.0.1. Microsoft's support for both ended on November 10, 2026.

## How a request flows

```text
IHttpRequestResultService
  Telemetry -> Cache (HybridCache) -> Base service
                                        |
                                        v  HttpClient "WebSparkHttpClient"
                             Resilience (per host)
                               -> your handlers
                                 -> Authentication
                                   -> network
```

## Common tasks

### Configure resilience

```csharp
builder.Services.AddHttpClientUtility(options =>
{
    options.EnableResilience = true;
    options.ResilienceOptions.MaxRetryAttempts = 3;
    options.ResilienceOptions.RetryDelay = TimeSpan.FromSeconds(1);
    options.ResilienceOptions.AttemptTimeout = TimeSpan.FromSeconds(5);
});
```

Or set the same names in the `HttpRequestResultPollyOptions` configuration section. Call `options.UseStandardResilience()` to use Microsoft's standard handler instead.

### Cache one user's data

```csharp
var request = new HttpRequestResult<Order[]>
{
    RequestPath = "https://api.example.com/me/orders",
    AuthenticationProvider = userAuthentication,
    CacheDurationMinutes = 5,
    CachePartitionKey = userId
};
```

### Set the timeout or add a handler

```csharp
builder.Services.AddTransient<TenantHandler>();
builder.Services.AddHttpClientUtility(
    options => options.EnableResilience = true,
    client => client
        .ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(30))
        .AddHttpMessageHandler<TenantHandler>());
```

### Use it with trimming or Native AOT

```csharp
var result = await http.HttpSendRequestResultAsync(request, AppJsonContext.Default.Product);

[JsonSerializable(typeof(Product))]
internal partial class AppJsonContext : JsonSerializerContext;
```

More in the [examples](https://nuget.makeboldspark.com/packages/http-client/examples/) and [API reference](https://nuget.makeboldspark.com/packages/http-client/api-reference/).

## Upgrade from v3

1. Move to .NET 10 or .NET 11, and update your selected packages to the coordinated suite version shown above.
2. If you use tracing, run `dotnet add package WebSpark.HttpClientUtility.OpenTelemetry`. Your code compiles as it is.
3. Check these changes:

| Change | What to do |
|---|---|
| Writes are not retried | Set `RetryUnsafeHttpMethods = true` only if repeating them is safe |
| Requests with credentials are not cached | Set `CachePartitionKey` |
| Timeout is 504 (was 408); open circuit and failed connection are 503 (were 500) | Compare `FailureKind` instead |
| The timeout includes reading the body | Raise it for large downloads |
| Your handlers run before authentication | Don't read `Authorization` in them |
| `Retries` and the argument of `AddHttpClientUtilityWithCaching` are gone; neither did anything | Remove them |

The [full upgrade guide](https://nuget.makeboldspark.com/packages/http-client/whats-new/) covers the rest. **If you are staying on 3.x, update to 3.0.1**, which fixes cached responses being shared between users and API keys being logged.

## Contributing

See the [shared build and release instructions](https://github.com/MakeBoldSolutions/NuGet) for contributions. Use the maintainer's existing private reporting channel for security reports.

```bash
dotnet build --configuration Release
dotnet test --configuration Release
```

Build prerequisites and commands are documented in the [suite README](https://github.com/MakeBoldSolutions/NuGet#build-and-verify).

## License

Licensed under [MIT](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.HttpClientUtility/LICENSE.txt). Original copyright notices are retained in the package's `LICENSE.txt`.
