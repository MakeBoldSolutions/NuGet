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
| ContinueOnTaskFailure | Allows other work to continue after a task fails |
| EnableProgressReporting | Enables progress-oriented processing features |
| EnableDetailedTelemetry | Retains detailed task measurements |
| EnableTaskStreaming | Enables streaming-oriented processing features |
| SchedulingStrategy | Selects the task ordering strategy |
| DependencyResolver | Supplies dependency ordering and validation |
| RetryPolicy | Configures task-level retry behavior |
| CircuitBreakerOptions | Configures fault isolation |

Use [the API reference](/api/task-list-processor/) for defaults and the complete options surface.

## Lifetimes

The standard registration uses singleton processor services. Do not capture a request-scoped service in a long-lived processor. Create a scope for each operation that needs scoped dependencies and dispose it when that operation finishes.

For independent batches, direct construction gives the operation its own processor lifetime:

```csharp
await using var processor = new TaskListProcessorEnhanced("independent-batch");
await processor.InitializeAsync();
```

Named registrations are available when your application needs separate option sets.
