using System.Collections.Concurrent;
using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WebSpark.TaskListProcessor.Core;
using WebSpark.TaskListProcessor.Interfaces;
using WebSpark.TaskListProcessor.LoadBalancing;
using WebSpark.TaskListProcessor.Models;
using WebSpark.TaskListProcessor.Options;
using WebSpark.TaskListProcessor.Scheduling;
using WebSpark.TaskListProcessor.Telemetry;

namespace TaskListProcessing.Tests;

[TestClass]
public sealed class SchedulingAndExportTests
{
    [TestMethod]
    public async Task TheSchedulerRunsEveryTaskWithinItsLimit()
    {
        var scheduler = TaskOrchestrationFactory.CreateAdvancedScheduler(TaskSchedulingStrategy.FirstInFirstOut, 2);
        int running = 0, most = 0;
        // The names are the same on purpose: a name does not identify a task here.
        var tasks = Enumerable.Range(0, 9).Select(_ => scheduler.ScheduleTask(new() { Name = "same", Factory = async token =>
        {
            most = Math.Max(most, Interlocked.Increment(ref running));
            await Task.Delay(10, token);
            Interlocked.Decrement(ref running);
            return null;
        } })).ToList();
        scheduler.Start();
        await WaitAsync(() => tasks.All(task => task.Status == TaskStatus.RanToCompletion));
        Assert.IsTrue(most <= 2);
        Assert.AreEqual(0, scheduler.GetStats().QueuedTasks);
        scheduler.Stop();
    }

    [TestMethod]
    public async Task TheSchedulerPutsPriorityFirstAmongAllWaitingTasks()
    {
        var scheduler = new AdvancedTaskScheduler(TaskSchedulingStrategy.Priority, 1);
        var order = new ConcurrentQueue<int>();
        foreach (var priority in new[] { 1, 2, 3, 4 })
            scheduler.ScheduleTask(new() { Name = $"p{priority}", Priority = priority, Factory = _ => { order.Enqueue(priority); return Task.FromResult<object?>(null); } });
        scheduler.Start();
        await WaitAsync(() => order.Count == 4);
        CollectionAssert.AreEqual(new[] { 4, 3, 2, 1 }, order.ToArray());
        scheduler.Stop();
    }

    [TestMethod]
    public async Task LeastLoadedSpreadsABatch()
    {
        using var balancer = TaskOrchestrationFactory.CreateLoadBalancer(3, LoadBalancingStrategy.LeastLoaded);
        await balancer.DistributeTasksAsync(Definitions(9));
        CollectionAssert.AreEqual(new[] { 3, 3, 3 }, balancer.GetProcessorUtilization().Select(processor => processor.TasksProcessed).ToArray());
    }

    [TestMethod]
    public async Task EachRecordIsExportedOnceAndAgainAfterAnError()
    {
        var exporter = new FlakyExporter();
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { TelemetryExporter = exporter });
        await processor.ProcessTaskDefinitionsAsync(Definitions(2));
        exporter.Fail = true;
        await processor.ProcessTaskDefinitionsAsync(Definitions(1));
        exporter.Fail = false;
        await processor.ProcessTaskDefinitionsAsync(Definitions(1));
        CollectionAssert.AreEqual(new[] { 2, 2 }, exporter.Exports.ToArray());
    }

    [TestMethod]
    public async Task TheHttpExporterSendsAuthorization()
    {
        var handler = new RecordingHandler();
        using var exporter = new HttpTelemetryExporter("https://collector.test/", new HttpClient(handler), new() { ["Authorization"] = "Bearer x", ["Content-Language"] = "en" });
        await exporter.ExportAsync([new TaskTelemetry("a", 1)]);
        Assert.AreEqual("Bearer x|en|application/json", handler.Seen);
    }

    [TestMethod]
    public async Task HealthIsJudgedByRecentWork()
    {
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { HealthCheckOptions = new() { HealthCheckWindow = TimeSpan.FromMilliseconds(200) } });
        Assert.IsTrue(processor.PerformHealthCheck().IsHealthy, "No work is not a failure.");
        await processor.ProcessTaskDefinitionsAsync([new() { Name = "bad", Factory = _ => throw new InvalidOperationException("bad") }]);
        Assert.IsFalse(processor.PerformHealthCheck().IsHealthy);
        await Task.Delay(300);
        Assert.IsTrue(processor.PerformHealthCheck().IsHealthy, "The failure is outside the window.");
    }

    [TestMethod]
    public async Task KeepsOnlyTheNewestResultsWhenLimited()
    {
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { MaxConcurrentTasks = 1, MaxRetainedResults = 3 });
        await processor.ProcessTaskDefinitionsAsync(Definitions(10));
        CollectionAssert.AreEqual(new[] { "t7", "t8", "t9" }, processor.TaskResults.Select(result => result.Name).ToArray());
        Assert.AreEqual(3, processor.Telemetry.Count);
    }

    [TestMethod]
    [Timeout(20_000, CooperativeCancellation = true)]
    public async Task LeavingAStreamEarlyCancelsTheRest()
    {
        await using var processor = new TaskListProcessorEnhanced("test", null, new() { MaxConcurrentTasks = 4 });
        int started = 0, cancelled = 0;
        var tasks = Enumerable.Range(0, 300).ToDictionary(index => $"t{index}", index => (Func<CancellationToken, Task<object?>>)(async token =>
        {
            Interlocked.Increment(ref started);
            if (index == 0) return null;
            try { await Task.Delay(TimeSpan.FromSeconds(60), token); }
            catch (OperationCanceledException) { Interlocked.Increment(ref cancelled); throw; }
            return null;
        }));
        await foreach (var _ in processor.ProcessTasksStreamAsync(tasks)) break;
        await WaitAsync(() => cancelled == started - 1);
        await Task.Delay(100);
        Assert.IsTrue(started <= 6, $"{started} tasks started, but only four can run at once.");
    }

    private static List<TaskDefinition> Definitions(int count) =>
        [.. Enumerable.Range(0, count).Select(index => new TaskDefinition { Name = $"t{index}", Factory = _ => Task.FromResult<object?>(index) })];

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var round = 0; round < 500 && !condition(); round++) await Task.Delay(20);
        Assert.IsTrue(condition(), "This did not happen within 10 seconds.");
    }

    private sealed class FlakyExporter : ITelemetryExporter
    {
        public bool Fail { get; set; }
        public ConcurrentQueue<int> Exports { get; } = new();
        public string Name => "Flaky";
        public bool IsEnabled => true;
        public Task ExportAsync(IEnumerable<TaskTelemetry> telemetry, CancellationToken cancellationToken = default)
        {
            if (Fail) throw new HttpRequestException("down");
            Exports.Enqueue(telemetry.Count());
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public string? Seen { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen = $"{request.Headers.Authorization}|{request.Content!.Headers.ContentLanguage}|{request.Content.Headers.ContentType!.MediaType}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
