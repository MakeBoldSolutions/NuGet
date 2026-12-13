---
layout: layouts/doc.njk
title: "Architecture and performance"
package: task-list-processor
tags: [docs]
order: 60
---

## Processing flow

1. Define named factories or task definitions.
2. Validate dependencies and apply the configured ordering strategy.
3. Admit work within the concurrency bound.
4. Execute with cancellation, timeout and fault policies.
5. Record results, progress and telemetry.

The enhanced processor is a facade over the task-processing services. The DI surface separates processing, batch/streaming work and telemetry through interfaces.

## Bound concurrency to the bottleneck

More concurrent tasks can increase memory use, connection pressure and downstream load. Measure your workload and choose `MaxConcurrentTasks` according to the resource you are using.

For CPU-bound work, compare against available processor capacity. For I/O-bound work, account for connection pools, upstream quotas and payload sizes. A concurrency limit does not create a request-rate limit by itself.

## Keep allocations and lifetime visible

Long-lived processors can retain results and telemetry. Streaming and memory-pooling options are available, but should be selected after measuring the workload and checking their lifetime contracts.

Create independent processors when independent batches should not share cancellation state or retained results. Dispose processors/scopes when their work is complete.

## Reproduce behavior

Use synthetic task factories and avoid external services when measuring orchestration overhead. The documentation examples run during the site build, while package CI exercises both .NET 10 and .NET 11 consumers.
