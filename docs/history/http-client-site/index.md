---
layout: layouts/base.njk
title: Home
description: A .NET library that wraps HttpClient with retries, circuit breakers, response caching, OpenTelemetry and batch execution, set up in one line.
permalink: /
---

<section class="hero">
  <div class="container">
    <div class="hero-inner">
      <p class="eyebrow">Open source .NET library</p>
      <h1>HttpClient, <span class="hero-accent">without the boilerplate.</span></h1>
      <p class="hero-tagline">WebSpark.HttpClientUtility gives you typed requests, safe retries, circuit breakers, caching and tracing behind one interface. You register it in one line and turn on only what you need.</p>
      <div class="hero-stats">
        <span class="stat">Version <strong>{{ nuget.version }}</strong></span>
        <span class="stat"><strong>{{ nuget.displayDownloads }}</strong> downloads</span>
        <span class="stat">.NET <strong>10 and 11</strong></span>
        <span class="stat"><strong>MIT</strong> license</span>
      </div>
      <div class="hero-cta">
        <code>dotnet add package WebSpark.HttpClientUtility</code>
      </div>
      <div class="cta-buttons">
        <a href="{{ '/getting-started/' | url }}" class="button primary">Get started</a>
        <a href="{{ site.demoUrl }}" class="button secondary" target="_blank" rel="noopener noreferrer">Try the live demo</a>
      </div>
    </div>
  </div>
</section>

<div class="container home-content">

> **New in v4:** .NET 10 and 11, writes that are never sent twice by accident, and a result that says why a request failed. [What changed and how to upgrade →]({{ '/whats-new/' | url }})

## Why use it

- **One line to set up.** Call `AddHttpClientUtility()` and inject `IHttpRequestResultService`.
- **Safe defaults.** Only requests that are safe to repeat are retried. Responses to requests with credentials are not cached unless you say whose they are. Secrets in URLs are redacted from logs.
- **Features you opt in to.** Caching, resilience and tracing are off until you turn them on, and you can add your own handlers to the same `HttpClient`.
- **Tested the way you use it.** Tests send requests through a real `HttpClient` on .NET 10 and .NET 11, with only the network faked.

## A quick example

```csharp
builder.Services.AddHttpClientUtility(options =>
{
    options.EnableCaching = true;
    options.EnableResilience = true;
});
```

```csharp
var result = await http.HttpSendRequestResultAsync(new HttpRequestResult<WeatherData>
{
    RequestPath = "https://api.example.com/weather/seattle",
    CacheDurationMinutes = 10
});

if (result.IsSuccessStatusCode)
{
    Console.WriteLine($"{result.ResponseResults?.Temperature}°C");
}
else
{
    Console.WriteLine($"Failed: {result.FailureKind}");
}
```

## What you get

**Retries and circuit breakers.**
They run inside `HttpClient`, on Microsoft.Extensions.Http.Resilience. Each host has its own circuit, so one outage doesn't spread. Prefer Microsoft's standard handler? It's one option away.

**Response caching.**
Set a duration per request. `HybridCache` keeps successful responses, shares one call between concurrent callers, and can use Redis or another distributed cache behind it.

**Clear failures.**
Every result says whether the server refused, the call timed out, the circuit was open or the caller cancelled.

**Authentication.**
Bearer, Basic and API key providers, applied per request and on every retry.

**Batch runs.**
Run every combination of environment, user and request, with progress and percentiles.

## Packages

| Package | Use it for |
|---|---|
| [WebSpark.HttpClientUtility](https://www.nuget.org/packages/WebSpark.HttpClientUtility) | Everything above |
| WebSpark.HttpClientUtility.OpenTelemetry | Tracing and exporters (new in v4) |
| [WebSpark.HttpClientUtility.Testing](https://www.nuget.org/packages/WebSpark.HttpClientUtility.Testing) | A fake network, so your tests run the real pipeline |
| [WebSpark.HttpClientUtility.Crawler](https://www.nuget.org/packages/WebSpark.HttpClientUtility.Crawler) | Crawling sites, with robots.txt and live progress |

## Using HttpClient without this library?

Our [HttpClient guidance for .NET 10 and 11]({{ '/guidance/' | url }}) covers connection lifetime, retries, timeouts, credentials and URLs you didn't choose.

## License

MIT. Free for commercial and open source use.

<div class="cta-buttons">
  <a href="{{ '/getting-started/' | url }}" class="button primary">Get started</a>
  <a href="{{ '/features/' | url }}" class="button secondary">See every feature</a>
</div>

</div>
