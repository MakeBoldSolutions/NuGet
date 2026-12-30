using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WebSpark.TaskListProcessor.Core;
using WebSpark.TaskListProcessor.Extensions;
using WebSpark.TaskListProcessor.Interfaces;

namespace TaskListProcessing.Tests;

[TestClass]
public sealed class MetricsTests
{
    [TestMethod]
    public async Task WithMetricsMeasuresEveryTask()
    {
        // Other tests can run at the same time, so each processor here has its own name.
        var measured = new ConcurrentQueue<string>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, current) => { if (instrument.Meter.Name == TaskListProcessorMetrics.MeterName) current.EnableMeasurementEvents(instrument); }
        };
        listener.SetMeasurementEventCallback<double>((_, value, tags, _) => measured.Enqueue($"{tags[0].Value} {tags[1].Value} {value >= 0}"));
        listener.Start();
        foreach (var name in new[] { "metrics-on", "metrics-off" })
        {
            var builder = new ServiceCollection().AddTaskListProcessor(name, _ => { });
            if (name == "metrics-on") builder.WithMetrics();
            await using var provider = builder.Services.BuildServiceProvider();
            var processor = provider.GetRequiredService<ITaskProcessor>();
            await processor.ExecuteTaskAsync("good", _ => Task.FromResult(1));
            await processor.ExecuteTaskAsync<int>("bad", async _ => { await Task.Yield(); throw new InvalidOperationException("bad"); });
        }
        CollectionAssert.AreEqual(new[] { "metrics-on success True", "metrics-on failure True" }, measured.Where(entry => entry.StartsWith("metrics-", StringComparison.Ordinal)).ToArray());
    }
}
