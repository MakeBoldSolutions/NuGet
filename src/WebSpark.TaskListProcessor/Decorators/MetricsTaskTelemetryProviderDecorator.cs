using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WebSpark.TaskListProcessor.Interfaces;
using WebSpark.TaskListProcessor.Models;
using WebSpark.TaskListProcessor.Telemetry;

namespace WebSpark.TaskListProcessor.Decorators;

/// <summary>
/// Metrics decorator for ITaskTelemetryProvider that adds metrics collection around telemetry operations.
/// </summary>
[Obsolete("This class only passes calls on. Use WithMetrics() on the builder or set the processor options.")]
public class MetricsTaskTelemetryProviderDecorator : ITaskTelemetryProvider
{
    private readonly ITaskTelemetryProvider _inner;

    public MetricsTaskTelemetryProviderDecorator(ITaskTelemetryProvider inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public IReadOnlyCollection<TaskTelemetry> Telemetry => _inner.Telemetry;
    public CircuitBreakerStats? CircuitBreakerStats => _inner.CircuitBreakerStats;

    public TelemetrySummary GetTelemetrySummary()
    {
        return _inner.GetTelemetrySummary();
    }

    public HealthCheckResult PerformHealthCheck()
    {
        return _inner.PerformHealthCheck();
    }

    public async Task ExportTelemetryAsync(CancellationToken cancellationToken = default)
    {
        await _inner.ExportTelemetryAsync(cancellationToken);
    }
}
