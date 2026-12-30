---
layout: layouts/doc.njk
title: "Installation and compatibility"
tags: [docs]
---

The coordinated package version is **{{ site.version }}**. Install the packages you use and keep your selected suite packages on that version.

## Requirements

| Package family | Library targets | Host compatibility |
|---|---|---|
| ApiTestSpark | .NET 10, .NET 11 | ASP.NET Core Minimal APIs |
| HTTP client and its three companions | .NET 10, .NET 11 | Console, service and ASP.NET Core applications |
| WebSpark.Slurper | .NET 10, .NET 11 | Dynamic extraction and serialization |
| WebSpark.DataSpark | .NET 10, .NET 11 | Console, service and ASP.NET Core applications |
| WebSpark.TaskListProcessor | .NET 10, .NET 11 | Async workloads and background processing |
| WebSpark.Bootswatch | .NET 10 | ASP.NET Core .NET 10 and .NET 11 hosts |

Use an SDK that supports your application's target framework. The package suite is exercised by isolated consumers on both supported runtimes.

## Install a package

For HTTP requests:

```bash
dotnet add package WebSpark.HttpClientUtility --version {{ site.version }}
```

For task processing:

```bash
dotnet add package WebSpark.TaskListProcessor --version {{ site.version }}
```

For API testing in an ASP.NET Core host:

```bash
dotnet add package ApiTestSpark --version {{ site.version }}
```

See [choosing packages](/guides/choosing-packages/) for the complete catalog.

## Register services before using them

HTTP services are registered with `AddHttpClientUtility()`. Bootswatch and the HTTP companion packages build on that registration. TaskListProcessor has its own DI registration or can be constructed directly.

- [HTTP quick start](/packages/http-client/getting-started/)
- [API workbench setup](/packages/api-test-spark/configuration/)
- [Theme integration](/packages/bootswatch/integration/)
- [Task processor quick start](/packages/task-list-processor/getting-started/)

## Upgrading existing applications

The 5.0 suite preserves package IDs, namespaces and signing identities. It includes the HTTP pipeline behavior introduced in 4.0. Review [migration](/guides/migration/) before moving from older versions, and align direct Microsoft.Extensions dependencies with your application's target framework.
