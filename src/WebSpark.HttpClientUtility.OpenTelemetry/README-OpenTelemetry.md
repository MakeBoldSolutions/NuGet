# WebSpark.HttpClientUtility.OpenTelemetry

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.HttpClientUtility.OpenTelemetry.svg)](https://www.nuget.org/packages/WebSpark.HttpClientUtility.OpenTelemetry/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.HttpClientUtility.OpenTelemetry/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.HttpClientUtility.OpenTelemetry) · [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/http/) · [Issues](https://github.com/MakeBoldSolutions/NuGet/issues)

Part of the coordinated [Make Bold Solutions NuGet suite](https://github.com/MakeBoldSolutions/NuGet). Release: **5.1.0**.
<!-- package-branding:end -->

[Documentation](https://nuget.makeboldspark.com/packages/opentelemetry/) · [API reference](https://nuget.makeboldspark.com/api/opentelemetry/)

OpenTelemetry tracing for [WebSpark.HttpClientUtility](https://www.nuget.org/packages/WebSpark.HttpClientUtility/). Before 4.0 these types were part of the base package; the namespace has not changed.

```bash
dotnet add package WebSpark.HttpClientUtility.OpenTelemetry --version 5.1.0
```

```csharp
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.OpenTelemetry;

builder.Services.AddHttpClientUtility();
builder.Services.AddWebSparkOpenTelemetry(tracing => tracing.AddOtlpExporter());

// Wraps the pipeline registered above in a span per logical request
builder.Services.AddWebSparkHttpRequestResultServiceWithOpenTelemetry();

// The resource belongs to your application, not to this library
builder.Services.AddOpenTelemetry().ConfigureResource(r => r.AddService("my-service"));
```

- URLs are redacted with the same function the library uses for its logs. Add your own parameter names with `HttpClientUtilityOptions.SensitiveQueryParameters`.
- Spans use the HTTP semantic conventions: `http.request.method`, `url.full`, `server.address`, `http.response.status_code`, `error.type`.
- Connection and request metrics come from .NET itself: add the `System.Net.Http` meter to your `MeterProvider`.

Supports .NET 10 and .NET 11.

## License

Licensed under [MIT](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.HttpClientUtility.OpenTelemetry/LICENSE.txt). Original copyright notices are retained in the package's `LICENSE.txt`.
