---
layout: layouts/doc.njk
title: "Tracing the HTTP pipeline"
package: opentelemetry
tags: [docs]
order: 10
---

The OpenTelemetry package owns the tracing types that were part of the HTTP base package before 4.0. Their namespace is retained.

## Registration

Call `AddWebSparkOpenTelemetry()` after the base HTTP registration. Register `AddWebSparkHttpRequestResultServiceWithOpenTelemetry()` when you want a logical request span around the full request-result pipeline.

The [compiled pipeline example](/packages/testing/pipeline/) registers the sources, decorator and fake network together.

## Exporters and resources

Choose console or OTLP exporting through the tracing builder. Set the resource's service name in the application. Libraries do not own your application's resource identity.

Use the `System.Net.Http` meter if you want the runtime's connection and request metrics.

## Redaction and span attributes

URLs use the same sensitive-query redaction policy as the HTTP logs. Add application-specific sensitive parameter names through `HttpClientUtilityOptions.SensitiveQueryParameters`.

Spans use HTTP semantic attributes such as `http.request.method`, `url.full`, `server.address`, `http.response.status_code` and `error.type`.

See the [overview](/packages/opentelemetry/) for exporter code and the [API reference](/api/opentelemetry/) for all registration overloads and decorators.
