---
layout: layouts/doc.njk
title: "Test the complete HTTP pipeline"
package: testing
tags: [docs]
order: 10
---

This example uses all four HTTP packages at version **{{ site.version }}**. It replaces only the network and verifies the real DI pipeline without reaching an external API.

```bash
dotnet add package WebSpark.HttpClientUtility --version {{ site.version }}
dotnet add package WebSpark.HttpClientUtility.Testing --version {{ site.version }}
dotnet add package WebSpark.HttpClientUtility.OpenTelemetry --version {{ site.version }}
dotnet add package WebSpark.HttpClientUtility.Crawler --version {{ site.version }}
```

Import `Microsoft.Extensions.DependencyInjection` and the four package namespaces, including `WebSpark.HttpClientUtility.RequestResult` and `WebSpark.HttpClientUtility.Testing.Fakes`.

<!-- snippet:http-pipeline -->

The response model:

<!-- snippet:weather-model -->

## Retries and sequential responses

Configure a failing response followed by success to test retries, and assert the network call count. Enable resilience for that case. Writes are not retried unless you explicitly opt in.

`ForRequest` supports path or predicate matching. `ThenOnNextRequest()` provides sequential responses, and `WithDelay` simulates a slow network.

## Assertions

Verify request counts, headers and predicates with the fake handler. The [overview](/packages/testing/) shows those operations; the [API reference](/api/testing/) lists all overloads.
