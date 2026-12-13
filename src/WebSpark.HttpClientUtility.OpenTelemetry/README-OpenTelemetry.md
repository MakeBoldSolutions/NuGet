<!-- suite-location -->
Maintained by **MakeBoldSolutions** in the [shared package repository](https://github.com/MakeBoldSolutions/NuGet). Build and release instructions are in its root README; the shared version comes from `eng/Version.props`. Live examples: [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com).

# WebSpark.HttpClientUtility.OpenTelemetry

OpenTelemetry tracing for [WebSpark.HttpClientUtility](https://www.nuget.org/packages/WebSpark.HttpClientUtility/). Before 4.0 these types were part of the base package; the namespace has not changed.

```bash
dotnet add package WebSpark.HttpClientUtility.OpenTelemetry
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
