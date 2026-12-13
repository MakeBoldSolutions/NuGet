---
layout: layouts/doc.njk
title: "Task processing quick start"
package: task-list-processor
tags: [docs]
order: 10
---

Install the published library rather than copying its source files into your application:

```bash
dotnet new console --framework net11.0
dotnet add package WebSpark.TaskListProcessor --version {{ site.version }}
```

## Process a collection of task factories

Import `WebSpark.TaskListProcessor.Core` and `WebSpark.TaskListProcessor.Models`.

<!-- snippet:tasks -->

The factories receive the operation's cancellation token. Each factory should return its own asynchronous operation and pass that token to any cancellable work.

The progress helper used by this console example:

<!-- snippet:progress-helper -->

## Inspect results

`TaskResults` exposes the recorded results after processing. Inspect `IsSuccessful` for each result and use its telemetry/error details when handling failures. A batch can finish with a mixture of successful and failed tasks.

For a single already-created task, use `ExecuteTaskAsync` as shown in the [package overview](/packages/task-list-processor/).

## Choose the next topic

- [Configuration and dependency injection](/packages/task-list-processor/dependency-injection/)
- [Task definitions and scheduling](/packages/task-list-processor/task-definitions/)
- [Progress and cancellation](/packages/task-list-processor/progress-and-cancellation/)
- [Errors, retries and telemetry](/packages/task-list-processor/errors-and-telemetry/)
- [Architecture and performance](/packages/task-list-processor/architecture/)
