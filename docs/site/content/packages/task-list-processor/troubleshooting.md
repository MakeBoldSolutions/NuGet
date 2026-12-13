---
layout: layouts/doc.njk
title: "Task processing FAQ"
package: task-list-processor
tags: [docs]
order: 70
---

## Which package and namespace do I use?

Install `WebSpark.TaskListProcessor` at **{{ site.version }}**. Current APIs use `WebSpark.TaskListProcessor.Core`, `.Models`, `.Interfaces` and `.Extensions`. Older guides referring to copying `TaskListProcessing` source folders are historical.

## Do I need dependency injection?

No. Construct `TaskListProcessorEnhanced` directly for a self-contained operation, or use `AddTaskListProcessor()` when your application resolves services through DI.

## Why does cancellation not stop my task immediately?

The task factory and the APIs it calls must observe the supplied token. Cancellation cannot force an arbitrary operation to roll back or stop executing.

## Why are progress callbacks still arriving?

An asynchronous `Progress<T>` observer can queue callbacks independently of the worker's completion. See [progress and cancellation](/packages/task-list-processor/progress-and-cancellation/).

## Why is a later task running before another one?

Concurrent completion order is not input order. Configure a scheduling strategy for admission order and a dependency resolver when tasks require predecessor completion.

## Can I repeat a failed task automatically?

Retry policies can repeat factories. First ensure the operation is safe to repeat, particularly when it writes data or also uses HTTP retries.

## Where did the earlier tutorials go?

Their current topics are covered by the quick start, DI, task-definition, progress, telemetry and architecture guides in this section. Original tutorial sources are preserved as [historical references](https://github.com/MakeBoldSolutions/NuGet/tree/main/docs/history/task-list-processor-guides).
