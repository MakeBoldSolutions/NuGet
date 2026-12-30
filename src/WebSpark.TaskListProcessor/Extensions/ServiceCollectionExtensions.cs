using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebSpark.TaskListProcessor.Core;
using WebSpark.TaskListProcessor.Interfaces;
using WebSpark.TaskListProcessor.Options;

namespace WebSpark.TaskListProcessor.Extensions;

/// <summary>
/// Extension methods for configuring TaskListProcessor services in dependency injection.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds TaskListProcessor services to the DI container with default configuration.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>A fluent configuration builder.</returns>
    public static ITaskProcessorBuilder AddTaskListProcessor(this IServiceCollection services)
    {
        return services.AddTaskListProcessor(_ => { });
    }

    /// <summary>
    /// Adds TaskListProcessor services to the DI container with custom configuration.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="configure">Configuration delegate for TaskListProcessor options.</param>
    /// <returns>A fluent configuration builder.</returns>
    public static ITaskProcessorBuilder AddTaskListProcessor(
        this IServiceCollection services,
        Action<TaskListProcessorOptions> configure)
    {
        // Configure options
        services.Configure(configure);
        services.AddSingleton<IValidateOptions<TaskListProcessorOptions>, TaskListProcessorOptions>();

        AddProcessors(services, null, provider => provider.GetRequiredService<IOptions<TaskListProcessorOptions>>().Value);

        // Register the enhanced processor for backward compatibility
        services.TryAddSingleton(provider => new TaskListProcessorEnhanced(
            "DI-Processor",
            provider.GetService<ILogger<TaskListProcessorEnhanced>>(),
            provider.GetRequiredService<IOptions<TaskListProcessorOptions>>().Value,
            provider.GetRequiredService<SharedProcessorState>()));

        return new TaskProcessorBuilder(services);
    }

    /// <summary>
    /// Adds TaskListProcessor services with a named configuration.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="name">The name of the processor instance.</param>
    /// <param name="configure">Configuration delegate for TaskListProcessor options.</param>
    /// <returns>A fluent configuration builder.</returns>
    public static ITaskProcessorBuilder AddTaskListProcessor(
        this IServiceCollection services,
        string name,
        Action<TaskListProcessorOptions> configure)
    {
        // Configure named options
        services.Configure(name, configure);

        AddProcessors(services, name, provider => provider.GetRequiredService<IOptionsMonitor<TaskListProcessorOptions>>().Get(name));

        return new TaskProcessorBuilder(services);
    }

    // The constructors have optional parameters, so the container would leave out the options without an error.
    private static void AddProcessors(IServiceCollection services, string? name, Func<IServiceProvider, TaskListProcessorOptions> getOptions)
    {
        services.TryAddSingleton(provider => new SharedProcessorState(getOptions(provider)));
        services.TryAddSingleton<ITaskProcessor>(provider => new TaskProcessor(
            name, provider.GetService<ILogger<TaskProcessor>>(), getOptions(provider), provider.GetRequiredService<SharedProcessorState>()));
        services.TryAddSingleton<ITaskBatchProcessor>(provider => new TaskBatchProcessor(
            name, provider.GetService<ILogger<TaskBatchProcessor>>(), getOptions(provider), provider.GetRequiredService<SharedProcessorState>()));
        services.TryAddSingleton<ITaskStreamProcessor>(provider => new TaskStreamProcessor(
            name, provider.GetService<ILogger<TaskStreamProcessor>>(), getOptions(provider), provider.GetRequiredService<SharedProcessorState>()));
        services.TryAddSingleton<ITaskTelemetryProvider>(provider => new TaskTelemetryProvider(
            name, provider.GetService<ILogger<TaskTelemetryProvider>>(), getOptions(provider), provider.GetRequiredService<SharedProcessorState>()));
    }
}

/// <summary>
/// Extension methods for decorator pattern support in DI.
/// </summary>
public static class ServiceCollectionDecoratorExtensions
{
    /// <summary>
    /// Decorates a service with the specified decorator type.
    /// </summary>
    /// <typeparam name="TInterface">The service interface type.</typeparam>
    /// <typeparam name="TDecorator">The decorator type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for method chaining.</returns>
    public static IServiceCollection Decorate<TInterface, TDecorator>(this IServiceCollection services)
        where TInterface : class
        where TDecorator : class, TInterface
    {
        // Find the existing service descriptor
        var descriptor = services.FirstOrDefault(s => s.ServiceType == typeof(TInterface));
        if (descriptor == null)
        {
            throw new InvalidOperationException($"Service {typeof(TInterface).Name} is not registered.");
        }

        // Remove the existing descriptor
        services.Remove(descriptor);

        // Register the decorator
        services.Add(ServiceDescriptor.Describe(
            typeof(TInterface),
            provider =>
            {
                // Create the original service
                var originalService = descriptor.ImplementationType != null
                    ? ActivatorUtilities.CreateInstance(provider, descriptor.ImplementationType)
                    : descriptor.ImplementationFactory?.Invoke(provider)
                    ?? descriptor.ImplementationInstance;

                // Create the decorator with the original service
                return ActivatorUtilities.CreateInstance(provider, typeof(TDecorator), originalService ?? throw new InvalidOperationException("Failed to create original service"));
            },
            descriptor.Lifetime));

        return services;
    }
}
