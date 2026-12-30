---
layout: layouts/doc.njk
title: "Errors, retries and telemetry"
package: task-list-processor
tags: [docs]
order: 50
---

## Distinguish a completed batch from successful work

Inspect each recorded result's `IsSuccessful` state. `ContinueOnTaskFailure` controls whether one failed task prevents other work from proceeding. Cancellation and timeout also need to be handled according to the processing API's contract.

## Retry at the right layer

Task-level retry policies repeat a factory. HTTP retries repeat a network operation. When both layers retry, their attempts can multiply. Choose one owner for retries when an operation has side effects and make repeating the factory safe.

Task definitions can override retry and timeout settings for individual work items. The timeout applies to each attempt. Pass a factory to `ExecuteTaskAsync`, not a running task: a task that has already started cannot be repeated.

## Circuit breakers

Configure circuit-breaker options when repeated failures should stop admitting more work temporarily. A breaker limits additional attempts; it cannot undo work already performed. Rejected tasks are in the results as failed, but not in the telemetry.

## Telemetry

`Telemetry` contains task measurements, and `CurrentProgress` exposes operation progress. Detailed telemetry and optional exporters are controlled by the processor options.

An exporter receives each record once. After a failed export, the same records are sent again next time. Health checks judge the work inside `HealthCheckWindow`, and are healthy when there was none.

Retained per-task data consumes memory. Set `MaxRetainedResults` for a processor that runs as long as your application, such as a registered one; the oldest results are dropped first. Choose the detail level and result lifetime for your workload, and avoid placing credentials or real sensitive payloads into telemetry metadata.

Use [the API reference](/api/task-list-processor/) for error models, retry policies, circuit-breaker options and exporters.
