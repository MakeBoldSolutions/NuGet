---
layout: layouts/base.njk
title: About
description: Why WebSpark.HttpClientUtility exists, how it is built, and how to contribute.
permalink: /about/
---

# About WebSpark.HttpClientUtility

A NuGet library that removes the boilerplate around HttpClient and adds the resilience, caching and telemetry most production code ends up needing.

## Purpose

We built WebSpark.HttpClientUtility to handle the same `HttpClient` problems that show up in every .NET codebase:

- **Less boilerplate:** no repeated client setup code
- **Resilience:** retries and circuit breakers built in
- **Caching:** response caching with minimal configuration
- **Observability:** telemetry and distributed tracing
- **Testing:** the `WebSpark.HttpClientUtility.Testing` package fakes the network while the real pipeline runs

## Architecture

Features are composed as a **pipeline** with two kinds of layer:

- **Result-level layers** (telemetry, caching) wrap `IHttpRequestResultService` and work with the typed result.
- **Transport layers** (retries, circuit breaking, authentication) are handlers inside the library's `HttpClient`, so they see every attempt and every real status code.

This lets you enable only what you need, add your own handlers to the same client, and test each behavior through a real `HttpClient`.

### Request pipeline

```
User code
    ↓
IHttpRequestResultService
    ↓
HttpRequestResultServiceTelemetry   result level (optional, outermost)
    ↓
HttpRequestResultServiceCache       result level, HybridCache (optional)
    ↓
HttpRequestResultService            builds the request, sends it, deserializes
    ↓
HttpClient "WebSparkHttpClient"     from IHttpClientFactory
    ↓
Resilience handler                  retry + circuit breaker, per host (optional)
    ↓
Your handlers                       added through configureClient
    ↓
AuthenticationHandler               always last, so every attempt has current credentials
    ↓
Network
```

Why is resilience a handler and not a decorator? The base service returns failures as values instead of throwing them, so a retry wrapped around it would never see anything to retry.

## Technology stack

- **Frameworks**: .NET 10, .NET 11
- **Resilience**: Microsoft.Extensions.Http.Resilience (retry and circuit breaker, built on Polly v8)
- **Caching**: Microsoft.Extensions.Caching.Hybrid (HybridCache)
- **Telemetry**: OpenTelemetry tracing with OTLP support, in its own package
- **Testing**: MSTest with Moq for mocking

## Version history

### v4.0.0

- Targets .NET 10 and .NET 11; support for .NET 8 and .NET 9 ended in November 2026
- Writes are not retried by default, each host has its own circuit, and slow attempts can time out on their own
- `FailureKind` says why a request failed
- OpenTelemetry moved to its own package
- Breaking changes: see [What's new in v4]({{ '/whats-new/' | url }})

### v3.0.1

- Security fixes: cached responses are no longer shared between users, and secrets in URLs are no longer logged
- A connection lost while reading the body is reported as a failure

### v3.0.0

- The HTTP pipeline is rebuilt on `IHttpClientFactory` handlers: retries and the circuit breaker run inside `HttpClient`, and authentication providers apply on every attempt
- Caching uses `HybridCache`: only successful GET and HEAD responses, a copy per caller, and caching is opt-in per request
- Responses stream above the configured threshold; source-generated JSON support for trimmed and Native AOT apps
- Breaking changes: see the [changelog](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/main/CHANGELOG.md)

### v2.5.1

- Dependency maintenance: bumped Microsoft.Extensions.* and ILLink.Tasks to 10.0.8, SourceLink to 10.0.300
- Removed unused CsvHelper and Markdig from Crawler package; removed unused xunit.abstractions from Testing package
- No API breaking changes

### v2.5.0
- Lockstep release metadata update across base, crawler, and testing packages
- Documentation and demo site refreshed to current feature set and versioning
- Stability and maintenance updates with no API breaking changes

### v2.4.0
- Tooling and dependency modernization across .NET and npm build pipelines
- Demo UX updates for batch execution workflows
- Documentation output refresh

### v2.3.0
- Added batch execution orchestration in the base package
- Added template substitution, concurrency controls, progress, and streaming sinks
- Added aggregate statistics with P50/P95/P99 latency percentiles

### v2.2.0
- Modern Vite/NPM build pipeline for demo application
- Enhanced NuGet package quality with Source Link and symbol packages
- Trimming and AOT readiness annotations
- Zero-warning build pipeline

### v2.1.0
- Added .NET 10 multi-targeting support
- Updated Microsoft.Extensions packages to 10.0.0
- All tests passing on .NET 8, 9, and 10

### v2.0.0
- Major: package split into base and crawler packages
- Base package reduced to 163 KB with 10 dependencies
- No breaking changes for core HTTP users

## Quality assurance

- **Automated tests**: the full MSTest suite runs on .NET 10 and .NET 11
- **Strong naming**: the assembly is signed
- **Nullable reference types**: full nullability annotations
- **Code analysis**: warning level 5 with .NET analyzers enabled
- **Multi-targeting**: .NET 10 and .NET 11
- **Source Link**: step-through debugging with symbol packages
- **Zero-warning builds**: any warning fails the build

## Contributing

Contributions are welcome. Here is how to help:

1. **Report issues**: found a bug? [Open an issue](https://github.com/markhazleton/WebSpark.HttpClientUtility/issues)
2. **Suggest features**: have an idea? [Start a discussion](https://github.com/markhazleton/WebSpark.HttpClientUtility/discussions)
3. **Submit pull requests**: [read the contributing guide](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/main/.github/CONTRIBUTING.md)

### Development setup

```bash
# Clone the repository
git clone https://github.com/markhazleton/WebSpark.HttpClientUtility.git

# Restore dependencies
dotnet restore

# Build
dotnet build --configuration Release

# Run tests
dotnet test --configuration Release
```

## Code of conduct

This project follows the [Contributor Covenant Code of Conduct](https://github.com/markhazleton/WebSpark.HttpClientUtility/blob/main/CODE_OF_CONDUCT.md).

## License

MIT license. Free for commercial and open source use.

```
Copyright (c) 2024 Mark Hazleton

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.
```

## Credits

### Author

**Mark Hazleton**
- GitHub: [@markhazleton](https://github.com/markhazleton)
- Website: [markhazleton.com](https://markhazleton.com)

### Built with

- [Microsoft.Extensions.Http.Resilience](https://learn.microsoft.com/dotnet/core/resilience/http-resilience) - Resilience handlers for HttpClient, built on [Polly](https://github.com/App-vNext/Polly)
- [OpenTelemetry](https://opentelemetry.io/) - Observability framework
- [HybridCache](https://learn.microsoft.com/aspnet/core/performance/caching/hybrid) - In-memory and distributed caching with stampede protection
- [MSTest](https://github.com/microsoft/testfx) - Testing framework

## Acknowledgments

Thank you to everyone who has improved this library through feedback, bug reports and pull requests.

## Project status

**Active.** We maintain this project and accept contributions.

- Regular updates and bug fixes
- Support for new .NET releases
- Issues and questions get answers
- Feature requests are welcome

## Community

- [NuGet Package](https://www.nuget.org/packages/WebSpark.HttpClientUtility)
- [GitHub Repository](https://github.com/markhazleton/WebSpark.HttpClientUtility)
- [Documentation](https://httpclientutility.makeboldspark.com/)
- [Issue Tracker](https://github.com/markhazleton/WebSpark.HttpClientUtility/issues)
- [Discussions](https://github.com/markhazleton/WebSpark.HttpClientUtility/discussions)

## Statistics

- **Version**: {{ nuget.version }}
- **Total downloads**: {{ nuget.displayDownloads }}
- **Target frameworks**: .NET 10, .NET 11
- **Tests**: automated suite on .NET 10 and .NET 11
- **License**: MIT

## Next steps

<div class="cta-buttons">
  <a href="{{ '/getting-started/' | url }}" class="button primary">Get started</a>
  <a href="https://github.com/markhazleton/WebSpark.HttpClientUtility" class="button secondary">View on GitHub</a>
</div>
