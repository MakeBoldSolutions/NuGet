---
layout: layouts/doc.njk
title: "Troubleshooting"
tags: [docs]
---

## Package restore or framework mismatch

Use the same suite version for selected packages. The version documented here is **{{ site.version }}**. Nine libraries target .NET 10 and .NET 11; Bootswatch uses a compatible .NET 10 assembly.

If NuGet reports a downgrade involving Microsoft.Extensions packages, inspect direct package references in your application. A direct older version can override the dependency group selected for your target framework.

## Missing services

Register `AddHttpClientUtility()` before Bootswatch, Crawler or tracing decorators. Register TaskListProcessor separately with `AddTaskListProcessor()` if you resolve its interfaces from DI.

## HTTP requests fail without throwing

Inspect `IsSuccessStatusCode`, `StatusCode` and `FailureKind` on the returned request result. A 503 can represent an upstream response, an open circuit or a connection failure. Cancellation is distinct from timeout.

See the [failure reference](/packages/http-client/api-reference/#failure-kinds) and [HTTP guidance](/packages/http-client/guidance/).

## Tracing spans are missing

Add the OpenTelemetry companion package, register its sources and select an exporter. If you want logical request spans around the pipeline, also register `AddWebSparkHttpRequestResultServiceWithOpenTelemetry()`. The application's resource/service name belongs to the host.

## Workbench is absent in production

ApiTestSpark limits environments by default. Review [configuration](/packages/api-test-spark/configuration/) and choose explicit access/environment settings for your host. Apply forwarded headers before the workbench when using a reverse proxy.

## Theme switcher or stylesheet is missing

Check the [layout integration](/packages/bootswatch/integration/), tag-helper registration and static assets. Register HTTP services first. Theme data failures fall back to Yeti.

## Task progress or results look incomplete

Await the processing operation and pass its cancellation token. A `Progress<T>` callback can be dispatched asynchronously; do not assume the callback queue has drained merely because your worker returned. See [progress and cancellation](/packages/task-list-processor/progress-and-cancellation/).

## Get help

Report issues in the [shared repository](https://github.com/MakeBoldSolutions/NuGet/issues). Include package version, target framework and a small reproduction using synthetic data. Keep credentials and real request payloads out of public reports.
