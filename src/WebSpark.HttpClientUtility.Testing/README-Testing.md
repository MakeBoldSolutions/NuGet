# WebSpark.HttpClientUtility.Testing

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Test the WebSpark HTTP pipeline with fake responses, request checks and any .NET test framework.

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.HttpClientUtility.Testing.svg)](https://www.nuget.org/packages/WebSpark.HttpClientUtility.Testing/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.HttpClientUtility.Testing/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/testing/) | [API reference](https://nuget.makeboldspark.com/api/testing/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/Home/Packages#testing-example)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.HttpClientUtility.Testing) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [MakeBoldSpark package suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.8.1**. Install only the packages your application needs.
<!-- package-branding:end -->

A fake network for testing code that uses [WebSpark.HttpClientUtility](https://www.nuget.org/packages/WebSpark.HttpClientUtility). Retries, authentication and caching run as they do in production; only the network is replaced.

Works with any test framework, on .NET 10 and .NET 11. Use the same version as the base package.

## Install

```bash
dotnet add package WebSpark.HttpClientUtility.Testing --version 5.8.1
```

## Test through the real pipeline

```csharp
using System.Net;
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.RequestResult;
using WebSpark.HttpClientUtility.Testing;
using WebSpark.HttpClientUtility.Testing.Fakes;

var network = new FakeHttpResponseHandler();
network.ForRequest("/api/weather")
    .RespondWith(HttpStatusCode.ServiceUnavailable)
    .ThenOnNextRequest()
    .RespondWith(HttpStatusCode.OK, new WeatherData("Seattle", 65));

var services = new ServiceCollection();
services.AddLogging();
services.AddHttpClientUtility(options => options.EnableResilience = true);
services.UseFakeHttpResponseHandler(network);

await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();
var http = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();

var result = await http.HttpSendRequestResultAsync(
    new HttpRequestResult<WeatherData> { RequestPath = "https://example.com/api/weather" });

network.VerifyRequestCount("/api/weather", Times.Exactly(2)); // The 503 was retried
```

Only GET, HEAD, OPTIONS and TRACE are retried by default, so a test that expects a POST to be retried needs `ResilienceOptions.RetryUnsafeHttpMethods = true`.

## Test a plain HttpClient

```csharp
var client = new HttpClient(network);
```

## Slow responses

```csharp
network.ForRequest("/api/weather")
    .WithDelay(TimeSpan.FromMilliseconds(500))
    .RespondWith(HttpStatusCode.OK, new WeatherData("Seattle", 65));
```

## Check what was sent

```csharp
network.VerifyRequest(
    request => request.Method == HttpMethod.Get && request.RequestUri?.AbsolutePath == "/api/weather",
    Times.Once());
network.VerifyHeader("X-API-Key", "secret-key");
```

`network.Requests` lists every request received.

## Good to know

- A sequence built with `ThenOnNextRequest()` answers in order, and its last response keeps answering.
- `ForRequest` also takes a predicate, to match on the method or headers.
- Each response gets its own copy of the content, and the handler is thread-safe.

## Links

- [Documentation](https://nuget.makeboldspark.com/packages/http-client/getting-started/)
- [Issues](https://github.com/MakeBoldSolutions/NuGet/issues)

## License

Licensed under [MIT](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.HttpClientUtility.Testing/LICENSE.txt). Original copyright notices are retained in the package's `LICENSE.txt`.
