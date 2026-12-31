# WebSpark.TaskListProcessor

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Run asynchronous work with bounded concurrency, cancellation, progress reporting and telemetry.

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.TaskListProcessor.svg)](https://www.nuget.org/packages/WebSpark.TaskListProcessor/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.TaskListProcessor/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/task-list-processor/) | [API reference](https://nuget.makeboldspark.com/api/task-list-processor/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/tasks/)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.TaskListProcessor) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [MakeBoldSpark package suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.8.1**. Install only the packages your application needs.
<!-- package-branding:end -->

Task orchestration for .NET 10 and .NET 11. It provides bounded concurrency, cancellation, progress reporting, telemetry, circuit breakers and scheduling.

## Install

```powershell
dotnet add package WebSpark.TaskListProcessor --version 5.8.1
```

## Execute a task

```csharp
using WebSpark.TaskListProcessor.Core;

await using var processor = new TaskListProcessorEnhanced("example");
var result = await processor.ExecuteTaskAsync("synthetic-task", Task.FromResult(7));
Console.WriteLine(result.IsSuccessful);
```

The packaged consumer uses this API on both supported frameworks. For larger workloads, use task definitions and the processing/streaming APIs; see the [package source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.TaskListProcessor) and [live task demonstrations](https://demo.makeboldspark.com/tasks).

The suite provides separate .NET 10 and .NET 11 dependency groups so logging, options and telemetry dependencies match the consuming framework. Existing .NET 11 applications should align any direct older Microsoft.Extensions package pins when adopting the suite.

Build and test from the suite repository root with `./eng/verify.ps1`. The [pre-consolidation guide](https://github.com/MakeBoldSolutions/NuGet/blob/main/docs/history/TaskListProcessor-README.md) is retained as historical reference; current build and publishing procedures are in the root README and `docs/PUBLISHING.md`.

## License

Licensed under [MIT](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.TaskListProcessor/LICENSE.txt). Original copyright notices are retained in the package's `LICENSE.txt`.
