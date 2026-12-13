---
layout: "layouts/doc.njk"
title: "Examples"
description: "Working code for requests, authentication, caching, error handling, concurrency, batch runs and tests."
package: "http-client"
section: "guide"
permalink: "/packages/http-client/examples/"
tags: ["docs"]
source: "docs/site/content/packages/http-client/examples.md"
---

These HTTP pipeline APIs are included in suite {{ site.version }}. They assume `http` is an injected `IHttpRequestResultService`.

More: [resilience and concurrency](/packages/http-client/examples/httpclient-decorator-pattern-scenarios/) · [crawler](/packages/http-client/examples/crawler-harvested-scenarios/)

## Requests

### GET

```csharp
var result = await http.HttpSendRequestResultAsync(
    new HttpRequestResult<Product> { RequestPath = "https://api.example.com/products/42" },
    ct: ct);
```

### POST JSON

```csharp
var request = new HttpRequestResult<Product>
{
    RequestPath = "https://api.example.com/products",
    RequestMethod = HttpMethod.Post,
    RequestBody = new StringContent(
        JsonSerializer.Serialize(new { Name = "Widget" }), Encoding.UTF8, "application/json")
};

var result = await http.HttpSendRequestResultAsync(request, ct: ct);
```

PUT and PATCH work the same way.

### POST a form

```csharp
var request = new HttpRequestResult<TokenResponse>
{
    RequestPath = "https://login.example.com/token",
    RequestMethod = HttpMethod.Post,
    RequestBody = new StringContent(
        $"grant_type=client_credentials&scope={Uri.EscapeDataString(scope)}",
        Encoding.UTF8,
        "application/x-www-form-urlencoded")
};
```

### DELETE

```csharp
var result = await http.HttpSendRequestResultAsync(new HttpRequestResult<string>
{
    RequestPath = $"https://api.example.com/products/{id}",
    RequestMethod = HttpMethod.Delete
}, ct: ct);
```

A 204 No Content response is a success with no body and no error.

### Query string

```csharp
var query = new QueryStringParametersList();
query.Add("category", "tools & parts");
query.Add("page", "2");

var request = new HttpRequestResult<Product[]>
{
    RequestPath = $"https://api.example.com/products{query.GetQueryStringPostfix()}"
};
```

## Authentication

### A token that refreshes itself

```csharp
public class OrdersClient(IHttpRequestResultService http, BearerTokenAuthenticationProvider authentication)
{
    public Task<HttpRequestResult<Order>> GetAsync(int id, CancellationToken ct) =>
        http.HttpSendRequestResultAsync(new HttpRequestResult<Order>
        {
            RequestPath = $"https://api.example.com/orders/{id}",
            AuthenticationProvider = authentication
        }, ct: ct);
}
```

```csharp
// One provider for the app's own identity, so its token is reused until it expires
services.AddSingleton(sp => new BearerTokenAuthenticationProvider(
    async ct => await GetTokenAsync(ct),
    sp.GetRequiredService<ILogger<BearerTokenAuthenticationProvider>>(),
    tokenExpiryDuration: TimeSpan.FromMinutes(50)));
```

Use a singleton only for the app's own identity. For a user's token, create the provider per request.

### API key

```csharp
var request = new HttpRequestResult<Product>
{
    RequestPath = "https://api.example.com/products/42",
    AuthenticationProvider = ApiKeyAuthenticationProvider.CreateXApiKeyProvider(
        apiKey, loggerFactory.CreateLogger<ApiKeyAuthenticationProvider>())
};
```

## Caching

### Shared data

```csharp
var request = new HttpRequestResult<Product[]>
{
    RequestPath = "https://api.example.com/products",
    CacheDurationMinutes = 60
};

var result = await http.HttpSendRequestResultAsync(request, ct: ct);
var fromCache = result.RequestContext.TryGetValue("CacheHit", out var hit) && hit is true;
```

### One user's data

```csharp
var request = new HttpRequestResult<Order[]>
{
    RequestPath = "https://api.example.com/me/orders",
    AuthenticationProvider = userAuthentication,
    CacheDurationMinutes = 5,
    CachePartitionKey = userId // Without this, a request with credentials is never cached
};
```

## Handling failures

```csharp
public async Task<IActionResult> GetProduct(int id, CancellationToken ct)
{
    var result = await http.HttpSendRequestResultAsync(new HttpRequestResult<Product>
    {
        RequestPath = $"https://api.example.com/products/{id}"
    }, ct: ct);

    return result.FailureKind switch
    {
        HttpFailureKind.None => Ok(result.ResponseResults),
        HttpFailureKind.HttpStatus when result.StatusCode == HttpStatusCode.NotFound => NotFound(),
        HttpFailureKind.Timeout => StatusCode(504),
        HttpFailureKind.CircuitOpen or HttpFailureKind.Connection => StatusCode(503),
        _ => StatusCode(502)
    };
}
```

## Correlation

```csharp
var request = new HttpRequestResult<Product>
{
    RequestPath = "https://api.example.com/products/42",
    CorrelationId = httpContext.TraceIdentifier
};
```

The ID is sent as an `X-Correlation-ID` header and appears in the log lines the library writes for this request.

<h2 id="batch-run">Batch run</h2>

Turn it on with `options.EnableBatchExecution = true`, then inject `IBatchExecutionService`.

```csharp
var configuration = new BatchExecutionConfiguration
{
    Environments =
    [
        new BatchEnvironment { Name = "Staging", BaseUrl = "https://staging.example.com" },
        new BatchEnvironment { Name = "Production", BaseUrl = "https://www.example.com" }
    ],
    Users =
    [
        new BatchUserContext
        {
            UserId = "john.doe",
            Properties = new Dictionary<string, string> { ["userId"] = "42" }
        }
    ],
    Requests =
    [
        new BatchRequestDefinition { Name = "Profile", Method = "GET", PathTemplate = "/api/users/{userId}" }
    ],
    Iterations = 5,
    MaxConcurrency = 4
};

var progress = new Progress<BatchProgress>(p =>
    Console.WriteLine($"{p.CompletedCount} of {p.TotalPlannedCount}"));

var run = await batchService.ExecuteAsync(configuration, progress: progress, ct: ct);

Console.WriteLine($"{run.Statistics.SuccessCount} succeeded, P95 {run.Statistics.P95Milliseconds} ms");
```

## In a background service

`IHttpRequestResultService` is a scoped service. A background service lives as long as the app, so create a scope for each round:

```csharp
public class PriceRefresher(IServiceScopeFactory scopes, ILogger<PriceRefresher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));

        do
        {
            await using var scope = scopes.CreateAsyncScope();
            var http = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();

            var result = await http.HttpSendRequestResultAsync(
                new HttpRequestResult<Product[]> { RequestPath = "https://api.example.com/products" },
                ct: stoppingToken);

            if (!result.IsSuccessStatusCode)
            {
                logger.LogWarning("Refresh failed: {Kind}", result.FailureKind);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
```

## Tests

### Check that a retry works

```csharp
[TestMethod]
public async Task GetProduct_FirstCallFails_IsRetried()
{
    var network = new FakeHttpResponseHandler();
    network.ForRequest("/products/42")
        .RespondWith(HttpStatusCode.ServiceUnavailable)
        .ThenOnNextRequest()
        .RespondWith(HttpStatusCode.OK, new Product(42, "Widget"));

    var services = new ServiceCollection();
    services.AddLogging();
    services.AddHttpClientUtility(options =>
    {
        options.EnableResilience = true;
        options.ResilienceOptions.RetryDelay = TimeSpan.FromMilliseconds(1);
    });
    services.UseFakeHttpResponseHandler(network);

    await using var provider = services.BuildServiceProvider();
    await using var scope = provider.CreateAsyncScope();
    var http = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();

    var result = await http.HttpSendRequestResultAsync(
        new HttpRequestResult<Product> { RequestPath = "https://api.example.com/products/42" });

    Assert.AreEqual("Widget", result.ResponseResults?.Name);
    network.VerifyRequestCount("/products/42", Times.Exactly(2));
}
```

### Check how you handle an error

```csharp
network.ForRequest("/products/42").RespondWith(HttpStatusCode.NotFound);
```

<div class="cta-buttons">
  <a href="/packages/http-client/api-reference/" class="button primary">API reference</a>
  <a href="https://demo.makeboldspark.com/http/" class="button secondary">Try the live demo</a>
</div>
