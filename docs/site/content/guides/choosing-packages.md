---
layout: layouts/doc.njk
title: "Choose your packages"
tags: [docs]
---

Each package is published separately. Shared release numbers describe the tested combination; you do not have to install every package.

| Need | Package | Guide |
|---|---|---|
| Interactive OpenAPI testing in your app | ApiTestSpark | [Workbench](/packages/api-test-spark/) |
| HTTP requests, authentication, resilience and caching | WebSpark.HttpClientUtility | [HTTP client](/packages/http-client/) |
| Website crawling and progress | WebSpark.HttpClientUtility.Crawler | [Crawler](/packages/crawler/) |
| HTTP tracing and exporters | WebSpark.HttpClientUtility.OpenTelemetry | [OpenTelemetry](/packages/opentelemetry/) |
| Fake network responses and request assertions | WebSpark.HttpClientUtility.Testing | [Testing](/packages/testing/) |
| Bootstrap themes and theme switching | WebSpark.Bootswatch | [Themes](/packages/bootswatch/) |
| Task scheduling, concurrency and progress | WebSpark.TaskListProcessor | [Task processing](/packages/task-list-processor/) |

| XML, JSON, CSV and structured HTML extraction | WebSpark.Slurper | [Slurper](/packages/slurper/) |
| CSV profiling, pivot tables and chart data | WebSpark.DataSpark | [DataSpark](/packages/dataspark/) |
| Barcode and QR Code generation as SVG or PNG | WebSpark.Barcode | [Barcode](/packages/barcode/) |

## Companion dependencies

The Crawler, OpenTelemetry and Testing packages depend on the base HTTP package. Bootswatch also uses its services to retrieve theme data. Register `AddHttpClientUtility()` before their services.

The Testing package belongs in your test project. It replaces the network handler while preserving the application's real HTTP pipeline.

## Package source and demonstrations

All source and package releases are maintained in [MakeBoldSolutions/NuGet](https://github.com/MakeBoldSolutions/NuGet). Interactive demonstrations are maintained separately in [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com).
