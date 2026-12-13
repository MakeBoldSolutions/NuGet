# WebSpark.TaskListProcessor

Task orchestration for .NET 10 and .NET 11, maintained by MakeBoldSolutions. It provides bounded concurrency, cancellation, progress reporting, telemetry, circuit breakers and scheduling.

This package is released with the other packages in [MakeBoldSolutions/NuGet](https://github.com/MakeBoldSolutions/NuGet). The first shared release version is **5.0.0**; NuGet.org ownership remains with **markhazleton**.

```powershell
dotnet add package WebSpark.TaskListProcessor --version 5.0.0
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

MIT license; the original license is included as `LICENSE.txt` in the package.
