---
layout: layouts/doc.njk
title: "Progress and cancellation"
package: task-list-processor
tags: [docs]
order: 40
---

Pass an `IProgress<TaskProgress>` observer and a `CancellationToken` to a processing operation. A report includes completed/total counts, current task information, elapsed time and completion state.

## Cancellation is cooperative

Create a cancellation source for the operation and pass its token through to task factories and the APIs they call.

```csharp
using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));
await processor.ProcessTasksAsync(factories, progress, cancellation.Token);
```

An operation that ignores its token can keep running after its caller asks for cancellation. Avoid blocking waits such as `.Result` or `.Wait()` inside factories.

## Callback execution

`Progress<T>` can dispatch callbacks asynchronously. In a UI application, construct it on the UI thread when you want reports posted to that synchronization context. In a console/test environment, callbacks may execute on a thread-pool thread.

The [quick start](/packages/task-list-processor/getting-started/) includes a small inline observer for a console example. Keep callbacks short and make shared state thread-safe; task completions can overlap.

## Completion and telemetry

Await the processing operation to know that its work has finished. Use the processor's recorded results and current progress to inspect final state. Do not assume an independently queued callback has already run merely because the worker returned.

The processor also exposes `ProgressChanged` and `TaskCompleted` events. See [the API reference](/api/task-list-processor/) for their contracts.
