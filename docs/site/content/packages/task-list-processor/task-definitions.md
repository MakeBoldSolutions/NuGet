---
layout: layouts/doc.njk
title: "Task definitions, batches and scheduling"
package: task-list-processor
tags: [docs]
order: 30
---

Use task factories for a simple named batch. Use `TaskDefinition` when individual tasks need priority, timeout, dependency or retry metadata.

Import `WebSpark.TaskListProcessor.Core` and `WebSpark.TaskListProcessor.Models`:

<!-- snippet:task-definitions -->

## Dependencies

Set `TaskDefinition.Dependencies` to task names and configure an `ITaskDependencyResolver` through the processor options. The resolver validates dependency relationships before ordering the work. A task starts after its dependencies have finished, whether or not they succeeded. Streaming ignores dependencies. Listing dependency names without configuring a resolver does not itself supply a dependency strategy.

## Scheduling

The processor supports scheduling strategies and task priorities. Select the strategy through `TaskListProcessorOptions.SchedulingStrategy` and choose concurrency independently through `MaxConcurrentTasks`.

Priority affects ordering; it does not replace dependencies or make a running operation preemptible.

## Batch and streaming interfaces

The DI registration also provides `ITaskBatchProcessor` and `ITaskStreamProcessor`. Their reference pages describe the input/result contracts and cancellation parameters. Streaming can reduce how much work and result data must be held at once.

See the [complete task API index](/api/task-list-processor/) and the [live task demonstrations](https://demo.makeboldspark.com/tasks).
