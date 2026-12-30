using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WebSpark.TaskListProcessor.Interfaces;
using WebSpark.TaskListProcessor.Models;
using WebSpark.TaskListProcessor.Telemetry;

namespace WebSpark.TaskListProcessor.Decorators;

/// <summary>
/// Telemetry export decorator for ITaskTelemetryProvider that adds automatic telemetry export capabilities.
/// </summary>
[Obsolete("This class only passes calls on. Use WithTelemetryExport() on the builder or set the processor options.")]
public class TelemetryExportDecorator : ITaskTelemetryProvider
{
    private readonly ITaskTelemetryProvider _inner;

    public TelemetryExportDecorator(ITaskTelemetryProvider inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public IReadOnlyCollection<TaskTelemetry> Telemetry => _inner.Telemetry;
    public CircuitBreakerStats? CircuitBreakerStats => _inner.CircuitBreakerStats;

    public TelemetrySummary GetTelemetrySummary()
    {
        var summary = _inner.GetTelemetrySummary();
        return summary;
    }

    public HealthCheckResult PerformHealthCheck()
    {
        var result = _inner.PerformHealthCheck();
        return result;
    }

    public async Task ExportTelemetryAsync(CancellationToken cancellationToken = default)
    {
        await _inner.ExportTelemetryAsync(cancellationToken);
    }
}
