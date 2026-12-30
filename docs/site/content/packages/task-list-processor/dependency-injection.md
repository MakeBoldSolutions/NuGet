---
layout: layouts/doc.njk
title: "Configuration and dependency injection"
package: task-list-processor
tags: [docs]
order: 20
---

Import `WebSpark.TaskListProcessor.Extensions` and the Microsoft DI extensions.

<!-- snippet:task-services -->

The registration adds the processor, batch/streaming interfaces, telemetry provider, options validation and the compatibility `TaskListProcessorEnhanced` facade.

## Common options

| Option | Purpose |
|---|---|
| MaxConcurrentTasks | Bounds the number of admitted concurrent tasks |
| DefaultTaskTimeout | Default time limit for one task |
| ContinueOnTaskFailure | When false, a failure stops the tasks of the batch that have not started yet; they are recorded as failed |
| EnableProgressReporting | Enables progress-oriented processing features |
| EnableDetailedTelemetry | Retains detailed task measurements |
| SchedulingStrategy | Selects the task ordering strategy |
| DependencyResolver | Supplies dependency ordering and validation |
| RetryPolicy | Repeats the factory of a failed task; `TaskDefinition.RetryPolicy` overrides it |
| CircuitBreakerOptions | Rejects tasks for a while after repeated failures |
| MaxRetainedResults | Limits how many results and telemetry records stay in memory; no limit by default |
| EnableMetrics | Measures every task with the `WebSpark.TaskListProcessor` meter |

Use [the API reference](/api/task-list-processor/) for defaults and the complete options surface.

## Turn features on with the builder

```csharp
services.AddTaskListProcessor(options => options.MaxConcurrentTasks = 4)
    .WithLogging()
    .WithRetryPolicy()
    .WithCircuitBreaker()
    .WithMetrics();
```

Each feature uses the settings in the options, or its defaults when there are none. `WithTelemetryExport()` sends telemetry after each batch to a registered `ITelemetryExporter`, or to the console. All processors of a registration share one circuit breaker, and `ITaskTelemetryProvider` reports on all of them.

Retries repeat the task, so only turn them on for work that is safe to repeat. To count tasks with OpenTelemetry, call `AddMeter(TaskListProcessorMetrics.MeterName)`.

## Lifetimes

The standard registration uses singleton processor services. Do not capture a request-scoped service in a long-lived processor. Create a scope for each operation that needs scoped dependencies and dispose it when that operation finishes.

For independent batches, direct construction gives the operation its own processor lifetime:

```csharp
await using var processor = new TaskListProcessorEnhanced("independent-batch");
await processor.InitializeAsync();
```

Named registrations are available when your application needs separate option sets.
