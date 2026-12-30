using Microsoft.Extensions.DependencyInjection;

namespace WebSpark.TaskListProcessor.Extensions;

/// <summary>
/// Fluent interface for configuring TaskProcessor services with decorators.
/// </summary>
public interface ITaskProcessorBuilder
{
    /// <summary>
    /// Gets the service collection being configured.
    /// </summary>
    IServiceCollection Services { get; }

    /// <summary>
    /// Adds logging decorator to task processors.
    /// </summary>
    /// <returns>The builder for method chaining.</returns>
    ITaskProcessorBuilder WithLogging();

    /// <summary>
    /// Measures the duration of every task with the meter named <see cref="Core.TaskListProcessorMetrics.MeterName"/>.
    /// </summary>
    /// <returns>The builder for method chaining.</returns>
    ITaskProcessorBuilder WithMetrics();

    /// <summary>
    /// Turns on the circuit breaker, with the default settings unless <c>CircuitBreakerOptions</c> is set. All processors share it.
    /// </summary>
    /// <returns>The builder for method chaining.</returns>
    ITaskProcessorBuilder WithCircuitBreaker();

    /// <summary>
    /// Retries failed tasks, with the default policy unless <c>RetryPolicy</c> is set. Only use it for tasks that are safe to repeat.
    /// </summary>
    /// <returns>The builder for method chaining.</returns>
    ITaskProcessorBuilder WithRetryPolicy();

    /// <summary>
    /// Exports telemetry after each batch, to <c>TelemetryExporter</c>, a registered <c>ITelemetryExporter</c>, or else the console.
    /// </summary>
    /// <returns>The builder for method chaining.</returns>
    ITaskProcessorBuilder WithTelemetryExport();

    /// <summary>
    /// Adds all standard decorators (logging, metrics, circuit breaker, retry and telemetry export).
    /// </summary>
    /// <returns>The builder for method chaining.</returns>
    ITaskProcessorBuilder WithAllDecorators();
}
