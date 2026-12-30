using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WebSpark.TaskListProcessor.Decorators;
using WebSpark.TaskListProcessor.Interfaces;
using WebSpark.TaskListProcessor.Options;
using WebSpark.TaskListProcessor.Scheduling;
using WebSpark.TaskListProcessor.Telemetry;

namespace WebSpark.TaskListProcessor.Extensions;

/// <summary>
/// Implementation of fluent builder for TaskProcessor configuration.
/// </summary>
internal class TaskProcessorBuilder : ITaskProcessorBuilder
{
    public IServiceCollection Services { get; }

    public TaskProcessorBuilder(IServiceCollection services)
    {
        Services = services;
    }

    public ITaskProcessorBuilder WithLogging()
    {
        Services.Decorate<ITaskProcessor, LoggingTaskProcessorDecorator>();
        Services.Decorate<ITaskBatchProcessor, LoggingTaskBatchProcessorDecorator>();
        Services.Decorate<ITaskStreamProcessor, LoggingTaskStreamProcessorDecorator>();
        Services.Decorate<ITaskTelemetryProvider, LoggingTaskTelemetryProviderDecorator>();
        return this;
    }

    // These features live in the processor itself. The builder only turns them on, and keeps settings that are already there.
    public ITaskProcessorBuilder WithMetrics() => Configure((options, _) => options.EnableMetrics = true);

    public ITaskProcessorBuilder WithCircuitBreaker() => Configure((options, _) => options.CircuitBreakerOptions ??= new CircuitBreakerOptions());

    public ITaskProcessorBuilder WithRetryPolicy() => Configure((options, _) => options.RetryPolicy ??= new RetryPolicy());

    public ITaskProcessorBuilder WithTelemetryExport() => Configure((options, provider) =>
        options.TelemetryExporter ??= provider.GetService<ITelemetryExporter>() ?? new ConsoleTelemetryExporter());

    private TaskProcessorBuilder Configure(Action<TaskListProcessorOptions, IServiceProvider> configure)
    {
        // Without a name, this applies to named options too.
        Services.AddSingleton<IPostConfigureOptions<TaskListProcessorOptions>>(provider =>
            new PostConfigureOptions<TaskListProcessorOptions>(null, options => configure(options, provider)));
        return this;
    }

    public ITaskProcessorBuilder WithAllDecorators()
    {
        return WithLogging()
            .WithMetrics()
            .WithCircuitBreaker()
            .WithRetryPolicy()
            .WithTelemetryExport();
    }
}
