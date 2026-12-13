---
layout: "layouts/doc.njk"
title: "HttpClient guidance for .NET 10 and 11"
description: "How to use HttpClient well on .NET 10 and .NET 11, as of December 2026, whether or not you use this library."
package: "http-client"
section: "guide"
permalink: "/packages/http-client/guidance/"
tags: ["docs"]
source: "docs/site/content/packages/http-client/guidance.md"
---

Guidance for HTTP APIs on .NET 10 and .NET 11. Most of it applies whether or not you use this library. Each section ends with what the library does for you.

## Let something manage connections

Don't create an `HttpClient` per request: each one opens its own connections, and they run out under load. Don't keep one forever with default settings either, because it won't notice DNS changes.

Use `IHttpClientFactory`, or one long-lived client that recycles its connections:

```csharp
var client = new HttpClient(new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(2)
});
```

**The library** uses the factory, which has recycled pooled connections this way since .NET 9. ([HttpClient guidelines](https://learn.microsoft.com/dotnet/fundamentals/networking/http/httpclient-guidelines))

## Retry only what is safe to repeat

A lost response doesn't mean the server did nothing. Retrying a POST can place an order twice. Microsoft's standard resilience handler retries **every** method unless you tell it not to:

```csharp
services.AddHttpClient("orders")
    .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods());
```

Retry in one place only. Three retries in your code around three in the client means up to sixteen calls to a service that is already struggling.

**The library** retries GET, HEAD, OPTIONS and TRACE by default, under both pipelines. ([HTTP resilience](https://learn.microsoft.com/dotnet/core/resilience/http-resilience))

## Set two timeouts, and include the body

- **Per attempt:** short, so a hung server leaves time for another try.
- **Total:** how long your caller will wait, including retries.

If you read with `HttpCompletionOption.ResponseHeadersRead`, `HttpClient.Timeout` stops counting when the headers arrive. A body that stalls can then wait forever. Pass a token that covers the read too:

```csharp
using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
budget.CancelAfter(TimeSpan.FromSeconds(30));

using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, budget.Token);
await using var body = await response.Content.ReadAsStreamAsync(budget.Token);
var product = await JsonSerializer.DeserializeAsync<Product>(body, cancellationToken: budget.Token);
```

**The library** applies the client's timeout to the whole call, body included, and has `AttemptTimeout`.

## Isolate hosts

A circuit breaker shared by several APIs lets one outage block them all. Use one client per API, or select the pipeline by host:

```csharp
services.AddHttpClient("partners")
    .AddStandardResilienceHandler()
    .SelectPipelineByAuthority();
```

**The library** keeps one circuit per host.

## Keep credentials with the request

`DefaultRequestHeaders` is shared by everyone using that client, and handlers from the factory outlive a single web request. Neither is a place for one user's token. Put it on the request:

```csharp
using var request = new HttpRequestMessage(HttpMethod.Get, url);
request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
```

The same goes for caching. If the response depends on who asked, the cache key must include who asked.

**The library** applies an `AuthenticationProvider` per request, and won't cache a request with credentials unless you set `CachePartitionKey`.

## Keep secrets out of URLs and logs

Query strings end up in logs, traces and proxies. Send keys in a header if the API allows it. `IHttpClientFactory` has redacted header values in its own logs since .NET 9, but that doesn't cover what your code logs.

**The library** redacts known secret parameters wherever it writes a URL, and lets you add names.

## Limit concurrency

`Task.WhenAll` over a thousand URLs starts a thousand requests. Set a limit:

```csharp
await Parallel.ForEachAsync(
    urls,
    new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct },
    async (url, token) => await ProcessAsync(url, token));
```

## Be careful with URLs you didn't choose

If a user can choose the URL, they can point your server at addresses only it can reach, such as a cloud metadata service. Checking the URL first isn't enough: a public page can redirect to a private address, and a name can resolve differently the second time. ([OWASP on SSRF](https://cheatsheetseries.owasp.org/cheatsheets/Server_Side_Request_Forgery_Prevention_Cheat_Sheet.html))

Check the address when the connection opens, in `SocketsHttpHandler.ConnectCallback`. Our live demo crawls sites that visitors enter, and [its handler](https://github.com/MakeBoldSolutions/NuGet/blob/main/WebSpark.HttpClientUtility.Web/Services/PublicNetworkOnly.cs) is a working example.

**The library** does not block private addresses, because many apps call internal services on purpose. Add the check if you crawl addresses that users supply.

## Read large responses as streams

Reading a body into a string before parsing holds it in memory twice. Deserialize from the stream, and use source-generated JSON if you trim or publish with Native AOT:

```csharp
var result = await http.HttpSendRequestResultAsync(request, AppJsonContext.Default.Product);

[JsonSerializable(typeof(Product))]
internal partial class AppJsonContext : JsonSerializerContext;
```

**The library** streams responses over 10 MB. We measured half the allocations for large JSON. The [threshold is configurable](/packages/http-client/features/#large-responses).

## Use the telemetry .NET already has

.NET emits HTTP metrics from the `System.Net.Http` meter. You don't need a library to count requests:

```csharp
services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics.AddMeter("System.Net.Http"));
```

**The library** adds spans for the whole operation, with the retries inside it.

## New in .NET 11

Worth knowing. None of it is required.

- **Compressed request bodies.** `GZipCompressedContent`, `BrotliCompressedContent` and `ZstandardCompressedContent` wrap another content. Check that the server accepts the encoding first.

  ```csharp
  using var content = new GZipCompressedContent(JsonContent.Create(product), CompressionLevel.Fastest);
  using var response = await client.PostAsync(url, content, ct);
  ```

- **HTTP/2 stream limits.** `SocketsHttpHandler.InitialHttp2MaxConcurrentStreams` sets how many streams to assume before the server states its own limit.
- **Runtime async** is in preview. You opt in by project, and this library ships without it.

On .NET 10 and later, HTTP/3 is turned off in trimmed and Native AOT apps unless you enable it.

## Which version to target

| Version | Type | Supported until |
|---|---|---|
| .NET 11 | Standard Term Support | November 2028 |
| .NET 10 | Long Term Support | November 2028 |
| .NET 9, .NET 8 | Ended | November 10, 2026 |

Both current versions end in the same month, so choose .NET 11 if you want its features and .NET 10 if you want to change less. ([.NET support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core))

<div class="cta-buttons">
  <a href="/packages/http-client/getting-started/" class="button primary">Get started</a>
  <a href="/packages/http-client/features/" class="button secondary">See every feature</a>
</div>
