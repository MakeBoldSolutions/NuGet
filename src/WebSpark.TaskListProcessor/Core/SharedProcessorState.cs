using System.Diagnostics.Metrics;
using WebSpark.TaskListProcessor.Models;
using WebSpark.TaskListProcessor.Options;
using WebSpark.TaskListProcessor.Telemetry;
using WebSpark.TaskListProcessor.Utilities;

namespace WebSpark.TaskListProcessor.Core;

/// <summary>
/// What the processors of one registration have in common. Without it, the telemetry provider would never see the work of the others.
/// </summary>
internal sealed class SharedProcessorState(TaskListProcessorOptions options) : IDisposable
{
    public ConcurrentResultCollection<TaskTelemetry> Telemetry { get; } = new();

    public CircuitBreaker? CircuitBreaker { get; } = options.CircuitBreakerOptions is { } breaker ? new(breaker) : null;

    public void Dispose() => Telemetry.Dispose();
}

/// <summary>Counts tasks and their duration for any .NET metrics listener, such as OpenTelemetry.</summary>
public static class TaskListProcessorMetrics
{
    /// <summary>The name of the meter to listen to.</summary>
    public const string MeterName = "WebSpark.TaskListProcessor";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>(
        "tasklistprocessor.task.duration", "s", "The duration of each task. For a retried task, this is its last attempt.");

    // The histogram also counts. Task names are left out, because they can have any number of values.
    internal static void Record(string processor, EnhancedTaskResult<object> result) =>
        Duration.Record(result.ExecutionTime.TotalSeconds,
            new("processor", processor),
            new("outcome", result.IsSuccessful ? "success" : "failure"));
}
