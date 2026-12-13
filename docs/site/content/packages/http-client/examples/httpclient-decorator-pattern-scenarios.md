---
layout: "layouts/doc.njk"
title: "Resilience and concurrency scenarios"
description: "Configure retries, isolate failures, repeat writes safely and limit concurrency."
package: "http-client"
section: "guide"
permalink: "/packages/http-client/examples/httpclient-decorator-pattern-scenarios/"
tags: ["docs"]
source: "docs/site/content/packages/http-client/examples/httpclient-decorator-pattern-scenarios.md"
---

## Configure from appsettings.json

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

```csharp
builder.Services.AddHttpClientUtility(options => options.EnableResilience = true);
```

Values you set in code win over configuration.

## Fit the retries into your timeout

```csharp
builder.Services.AddHttpClientUtility(
    options =>
    {
        options.EnableResilience = true;
        options.ResilienceOptions.MaxRetryAttempts = 2;
        options.ResilienceOptions.RetryDelay = TimeSpan.FromMilliseconds(500);
        options.ResilienceOptions.AttemptTimeout = TimeSpan.FromSeconds(3);
    },
    client => client.ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(15)));
```

Three attempts of up to 3 seconds each, plus the waits between them, fit inside 15 seconds.

## Find out what happened

```csharp
var result = await http.HttpSendRequestResultAsync(
    new HttpRequestResult<Product> { RequestPath = "https://api.example.com/products/42" }, ct: ct);

if (result.FailureKind != HttpFailureKind.None)
{
    result.RequestContext.TryGetValue("RetryCount", out var retries);
    logger.LogWarning("{Kind} after {Retries} retries", result.FailureKind, retries ?? 0);
}
```

## Repeat a write safely

Retry a POST only if the API recognises a repeat. Many do, through an idempotency key:

```csharp
builder.Services.AddHttpClientUtility(options =>
{
    options.EnableResilience = true;
    options.ResilienceOptions.RetryUnsafeHttpMethods = true;
});
```

```csharp
var request = new HttpRequestResult<Order>
{
    RequestPath = "https://api.example.com/orders",
    RequestMethod = HttpMethod.Post,
    RequestHeaders = new Dictionary<string, string> { ["Idempotency-Key"] = orderId.ToString() },
    RequestBody = new StringContent(json, Encoding.UTF8, "application/json")
};
```

Every attempt sends the same key. The setting applies to every request on the client, so use it only if all your writes are safe to repeat.

## Use your own pipeline

Leave `EnableResilience` off and add any handler. Authentication still runs inside it, on every attempt.

```csharp
builder.Services.AddHttpClientUtility(
    options => { },
    client => client.AddResilienceHandler("custom", pipeline =>
    {
        var retry = new HttpRetryStrategyOptions { MaxRetryAttempts = 1 };
        retry.DisableForUnsafeHttpMethods();

        pipeline.AddRetry(retry);
        pipeline.AddTimeout(TimeSpan.FromSeconds(2));
    }));
```

## Many requests at once

```csharp
var results = new ConcurrentBag<HttpRequestResult<Product>>();

await Parallel.ForEachAsync(
    productIds,
    new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct },
    async (id, token) => results.Add(await http.HttpSendRequestResultAsync(
        new HttpRequestResult<Product> { RequestPath = $"https://api.example.com/products/{id}" },
        ct: token)));
```

Always set a limit. `Task.WhenAll` over a long list starts everything at once.
