using Microsoft.Extensions.Options;
using System;
using System.Linq;
using WebSpark.TaskListProcessor.Interfaces;
using WebSpark.TaskListProcessor.Scheduling;

namespace WebSpark.TaskListProcessor.Options;

/// <summary>
/// Enhanced configuration options for TaskListProcessor with validation support.
/// </summary>
public class TaskListProcessorOptions : IValidateOptions<TaskListProcessorOptions>
{
    /// <summary>
    /// Gets or sets the default timeout for individual tasks.
    /// </summary>
    public TimeSpan DefaultTaskTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Gets or sets the maximum number of concurrent tasks.
    /// </summary>
    public int MaxConcurrentTasks { get; set; } = Environment.ProcessorCount * 2;

    /// <summary>
    /// Gets or sets whether to continue processing when a task fails. When false, tasks of the batch that have not started yet are recorded as failed and never run.
    /// </summary>
    public bool ContinueOnTaskFailure { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to collect detailed telemetry.
    /// </summary>
    public bool EnableDetailedTelemetry { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to enable progress reporting.
    /// </summary>
    public bool EnableProgressReporting { get; set; } = false;

    /// <summary>
    /// Gets or sets how many results and telemetry records to keep, or null to keep all of them. The oldest are dropped first.
    /// Set it for a processor that runs as long as the application, or its memory use keeps growing.
    /// </summary>
    public int? MaxRetainedResults { get; set; }

    /// <summary>
    /// Gets or sets whether to measure every task with the meter named <see cref="Core.TaskListProcessorMetrics.MeterName"/>.
    /// </summary>
    public bool EnableMetrics { get; set; }

    /// <summary>
    /// Gets or sets whether to enable memory pooling for better performance.
    /// </summary>
    public bool EnableMemoryPooling { get; set; } = false;

    /// <summary>
    /// Has no effect: streaming is always available. It remains so that existing code still compiles.
    /// </summary>
    public bool EnableTaskStreaming { get; set; } = false;

    /// <summary>
    /// Gets or sets the retry policy for failed tasks.
    /// </summary>
    public RetryPolicy? RetryPolicy { get; set; }

    /// <summary>
    /// Gets or sets the circuit breaker configuration.
    /// </summary>
    public CircuitBreakerOptions? CircuitBreakerOptions { get; set; }

    /// <summary>
    /// Gets or sets the telemetry exporter for external monitoring systems.
    /// </summary>
    public ITelemetryExporter? TelemetryExporter { get; set; }

    /// <summary>
    /// Gets or sets the health check configuration.
    /// </summary>
    public HealthCheckOptions? HealthCheckOptions { get; set; }

    /// <summary>
    /// Gets or sets the task dependency resolver. With one, a task starts after its dependencies have finished, whether or not they succeeded.
    /// </summary>
    public ITaskDependencyResolver? DependencyResolver { get; set; }

    /// <summary>
    /// Gets or sets the memory pool configuration.
    /// </summary>
    public MemoryPoolOptions? MemoryPoolOptions { get; set; }

    /// <summary>
    /// Gets or sets custom metadata for the processor instance.
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();

    /// <summary>
    /// Gets or sets the task scheduling strategy.
    /// </summary>
    public TaskSchedulingStrategy SchedulingStrategy { get; set; } = TaskSchedulingStrategy.FirstInFirstOut;

    /// <summary>
    /// Has no effect. It remains so that existing code still compiles.
    /// </summary>
    public int MaxQueueSize { get; set; } = 1000;

    /// <summary>
    /// Has no effect. It remains so that existing code still compiles.
    /// </summary>
    public TaskExecutionContextOptions? ExecutionContextOptions { get; set; }

    /// <summary>
    /// Validates the configuration options.
    /// </summary>
    /// <param name="name">The options name.</param>
    /// <param name="options">The options to validate.</param>
    /// <returns>Validation result.</returns>
    public ValidateOptionsResult Validate(string? name, TaskListProcessorOptions options)
    {
        var failures = new List<string>();

        if (options.MaxConcurrentTasks <= 0)
            failures.Add("MaxConcurrentTasks must be greater than 0");

        if (options.DefaultTaskTimeout <= TimeSpan.Zero)
            failures.Add("DefaultTaskTimeout must be positive");

        if (options.MaxRetainedResults is <= 0)
            failures.Add("MaxRetainedResults must be greater than 0");

        if (options.MaxQueueSize <= 0)
            failures.Add("MaxQueueSize must be greater than 0");

        // Validate retry policy if present
        if (options.RetryPolicy != null)
        {
            var retryValidation = options.RetryPolicy.Validate();
            if (!retryValidation.IsValid)
                failures.AddRange(retryValidation.Errors.Select(e => $"RetryPolicy: {e}"));
        }

        // Validate circuit breaker options if present
        if (options.CircuitBreakerOptions != null)
        {
            var cbValidation = options.CircuitBreakerOptions.Validate();
            if (!cbValidation.IsValid)
                failures.AddRange(cbValidation.Errors.Select(e => $"CircuitBreaker: {e}"));
        }

        // Validate memory pool options if present
        if (options.MemoryPoolOptions != null)
        {
            var mpValidation = options.MemoryPoolOptions.Validate();
            if (!mpValidation.IsValid)
                failures.AddRange(mpValidation.Errors.Select(e => $"MemoryPool: {e}"));
        }

        return failures.Any()
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
