using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WebSpark.TaskListProcessor;
using WebSpark.TaskListProcessor.Core;
using WebSpark.TaskListProcessor.Extensions;
using WebSpark.TaskListProcessor.Interfaces;
using WebSpark.TaskListProcessor.Models;
using WebSpark.TaskListProcessor.Options;
using WebSpark.TaskListProcessor.Scheduling;
using WebSpark.TaskListProcessor.Telemetry;

namespace TaskListProcessing.Tests;

/// <summary>Checks that settings really change what the processors do.</summary>
[TestClass]
public sealed class ConfiguredFeatureTests
{
    private static readonly RetryPolicy Quick = new() { MaxRetryAttempts = 2, BaseDelay = TimeSpan.Zero };

    [TestMethod]
    public async Task OptionsReachTheRegisteredProcessors()
    {
        await using var provider = Build(options => options.MaxConcurrentTasks = 1);
        int running = 0, most = 0;
        await provider.GetRequiredService<ITaskBatchProcessor>().ProcessTasksAsync(Factories(6, async token =>
        {
            most = Math.Max(most, Interlocked.Increment(ref running));
            await Task.Delay(10, token);
            Interlocked.Decrement(ref running);
            return null;
        }));
        Assert.AreEqual(1, most);
    }

    [TestMethod]
    public async Task NamedOptionsReachTheRegisteredProcessors()
    {
        await using var provider = new ServiceCollection().AddTaskListProcessor("named", options => options.DefaultTaskTimeout = TimeSpan.FromMilliseconds(30))
            .Services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ITaskProcessor>().ExecuteTaskAsync("slow", async token => { await Task.Delay(5_000, token); return 1; });
        Assert.IsFalse(result.IsSuccessful);
    }

    [TestMethod]
    public async Task WithRetryPolicyRunsTheFactoryAgain()
    {
        await using var provider = Build(options => options.RetryPolicy = Quick, builder => builder.WithRetryPolicy());
        var calls = 0;
        var result = await provider.GetRequiredService<ITaskProcessor>().ExecuteTaskAsync("flaky", _ => ++calls < 3 ? throw new HttpRequestException("busy") : Task.FromResult(7));
        Assert.AreEqual(3, calls);
        Assert.AreEqual(7, result.Data);
        Assert.AreEqual(3, result.AttemptNumber);
    }

    [TestMethod]
    public async Task WithRetryPolicyHasADefaultPolicy()
    {
        await using var provider = Build(builder: builder => builder.WithRetryPolicy());
        var calls = 0;
        await provider.GetRequiredService<ITaskBatchProcessor>().ProcessTasksAsync(new Dictionary<string, Func<CancellationToken, Task<object?>>>
        {
            ["flaky"] = _ => ++calls < 2 ? throw new HttpRequestException("busy") : Task.FromResult<object?>(1)
        });
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public async Task ARunningTaskIsNotRetried()
    {
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { RetryPolicy = Quick });
        var result = await processor.ExecuteTaskAsync("started", Task.FromException<int>(new HttpRequestException("busy")));
        Assert.IsFalse(result.IsSuccessful);
        Assert.AreEqual(1, result.AttemptNumber);
    }

    [TestMethod]
    public async Task ATaskCanHaveItsOwnRetryPolicy()
    {
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { RetryPolicy = new() { MaxRetryAttempts = 0 } });
        var calls = 0;
        await processor.ProcessTaskDefinitionsAsync([new() { Name = "flaky", RetryPolicy = Quick, Factory = _ => ++calls < 3 ? throw new HttpRequestException("busy") : Task.FromResult<object?>(1) }]);
        Assert.AreEqual(3, calls);
        Assert.IsTrue(processor.TaskResults.Single().IsSuccessful);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)]
    public async Task TimeoutsAlsoApplyWithRetries()
    {
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { RetryPolicy = Quick });
        var calls = 0;
        await processor.ProcessTaskDefinitionsAsync([new()
        {
            Name = "slow", Timeout = TimeSpan.FromMilliseconds(30),
            Factory = async token => { calls++; await Task.Delay(TimeSpan.FromSeconds(20), token); return null; }
        }]);
        Assert.IsFalse(processor.TaskResults.Single().IsSuccessful);
        Assert.AreEqual(3, calls);
    }

    [TestMethod]
    public async Task CancellingStopsTheRetries()
    {
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { RetryPolicy = Quick });
        using var source = new CancellationTokenSource();
        var calls = 0;
        await Assert.ThrowsAsync<OperationCanceledException>(() => processor.ProcessTaskDefinitionsAsync([new()
        {
            Name = "stopped",
            Factory = token => { calls++; source.Cancel(); token.ThrowIfCancellationRequested(); return Task.FromResult<object?>(null); }
        }], cancellationToken: source.Token));
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public async Task WithCircuitBreakerStopsRepeatedFailures()
    {
        await using var provider = Build(options => options.CircuitBreakerOptions = new() { FailureThreshold = 2 }, builder => builder.WithCircuitBreaker());
        var processor = provider.GetRequiredService<ITaskProcessor>();
        var calls = 0;
        for (var index = 0; index < 5; index++)
            await processor.ExecuteTaskAsync<int>("down", async _ => { calls++; await Task.Yield(); throw new HttpRequestException("down"); });
        Assert.AreEqual(2, calls);
        Assert.AreEqual(CircuitBreakerState.Open, provider.GetRequiredService<ITaskTelemetryProvider>().CircuitBreakerStats!.State);
    }

    [TestMethod]
    public async Task ResultsIncludeTasksRejectedByTheCircuitBreaker()
    {
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { MaxConcurrentTasks = 1, CircuitBreakerOptions = new() { FailureThreshold = 2 } });
        await processor.ProcessTasksAsync(Factories(5, _ => throw new HttpRequestException("down")));
        Assert.AreEqual(5, processor.TaskResults.Count);
        Assert.AreEqual(3, processor.TaskResults.Count(result => result.ErrorMessage!.Contains("Circuit breaker")));
    }

    [TestMethod]
    public async Task TheTelemetryProviderSeesTheWorkOfEveryProcessor()
    {
        await using var provider = Build();
        await provider.GetRequiredService<ITaskProcessor>().ExecuteTaskAsync("one", async _ => { await Task.Yield(); return 1; });
        await provider.GetRequiredService<ITaskBatchProcessor>().ProcessTasksAsync(Factories(2, _ => Task.FromResult<object?>(1)));
        await foreach (var _ in provider.GetRequiredService<ITaskStreamProcessor>().ProcessTasksStreamAsync(Factories(3, _ => Task.FromResult<object?>(1)))) { }
        Assert.AreEqual(6, provider.GetRequiredService<ITaskTelemetryProvider>().GetTelemetrySummary().TotalTasks);
    }

    [TestMethod]
    public async Task WithTelemetryExportUsesTheRegisteredExporterOncePerBatch()
    {
        var exporter = new CountingExporter();
        var services = new ServiceCollection().AddSingleton<ITelemetryExporter>(exporter);
        services.AddTaskListProcessor().WithTelemetryExport();
        await using var provider = services.BuildServiceProvider();
        await provider.GetRequiredService<ITaskBatchProcessor>().ProcessTasksAsync(Factories(2, _ => Task.FromResult<object?>(1)));
        CollectionAssert.AreEqual(new[] { 2 }, exporter.Exports.ToArray());
    }

    [TestMethod]
    public async Task ATaskStartsAfterItsDependenciesHaveFinished()
    {
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { MaxConcurrentTasks = 8, DependencyResolver = new TopologicalTaskDependencyResolver() });
        var events = new ConcurrentQueue<string>();
        await processor.ProcessTaskDefinitionsAsync([Step("report", "load", "clean"), Step("clean", "load"), Step("load"), Step("other")]);
        var order = events.ToList();
        Assert.IsTrue(order.IndexOf("load end") < order.IndexOf("clean start"));
        Assert.IsTrue(order.IndexOf("clean end") < order.IndexOf("report start"));
        Assert.IsTrue(order.IndexOf("other start") < order.IndexOf("load end"), "Independent tasks still run together.");

        TaskDefinition Step(string name, params string[] dependencies) => new()
        {
            Name = name, Dependencies = dependencies,
            Factory = async token => { events.Enqueue(name + " start"); await Task.Delay(50, token); events.Enqueue(name + " end"); return null; }
        };
    }

    [TestMethod]
    public async Task StopsTheBatchAfterAFailureWhenAsked()
    {
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { MaxConcurrentTasks = 1, ContinueOnTaskFailure = false });
        var calls = 0;
        var tasks = Factories(5, _ => ++calls == 2 ? throw new InvalidOperationException("broken") : Task.FromResult<object?>(1));
        await processor.ProcessTasksAsync(tasks);
        Assert.AreEqual(2, calls);
        Assert.AreEqual(5, processor.TaskResults.Count);
        Assert.AreEqual(3, processor.TaskResults.Count(result => result.ErrorMessage?.Contains("'task1' failed") == true));
        await processor.ProcessTasksAsync(Factories(1, _ => Task.FromResult<object?>(1)));
        Assert.IsTrue(processor.TaskResults.Last().IsSuccessful, "A failure does not stop the next batch.");
    }

    [TestMethod]
    public async Task StreamedDefinitionsKeepTheirSettings()
    {
        await using var provider = Build();
        var calls = 0;
        var results = new List<EnhancedTaskResult<object>>();
        await foreach (var result in provider.GetRequiredService<ITaskStreamProcessor>().ProcessTaskDefinitionsStreamAsync(
            [new() { Name = "flaky", RetryPolicy = Quick, Factory = _ => ++calls < 3 ? throw new HttpRequestException("busy") : Task.FromResult<object?>(1) }]))
            results.Add(result);
        Assert.IsTrue(results.Single().IsSuccessful);
    }

    [TestMethod]
    public async Task StreamingNothingEndsAtOnce()
    {
        await using var provider = Build();
        await foreach (var _ in provider.GetRequiredService<ITaskStreamProcessor>().ProcessTasksStreamAsync(Factories(0, _ => Task.FromResult<object?>(1)))) Assert.Fail();
    }

    private static ServiceProvider Build(Action<TaskListProcessorOptions>? configure = null, Action<ITaskProcessorBuilder>? builder = null)
    {
        var services = new ServiceCollection();
        var processors = services.AddTaskListProcessor(configure ?? (_ => { }));
        builder?.Invoke(processors);
        return services.BuildServiceProvider();
    }

    private static Dictionary<string, Func<CancellationToken, Task<object?>>> Factories(int count, Func<CancellationToken, Task<object?>> factory) =>
        Enumerable.Range(0, count).ToDictionary(index => $"task{index}", _ => factory);

    private sealed class CountingExporter : ITelemetryExporter
    {
        public ConcurrentQueue<int> Exports { get; } = new();
        public string Name => "Counting";
        public bool IsEnabled => true;
        public Task ExportAsync(IEnumerable<TaskTelemetry> telemetry, CancellationToken cancellationToken = default)
        {
            Exports.Enqueue(telemetry.Count());
            return Task.CompletedTask;
        }
    }
}
