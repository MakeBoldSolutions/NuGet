using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Trace;
using WebSpark.HttpClientUtility.ClientService;
using WebSpark.HttpClientUtility.RequestResult;

namespace WebSpark.HttpClientUtility.OpenTelemetry;

/// <summary>
/// Extension methods for configuring OpenTelemetry with WebSpark.HttpClientUtility services.
/// </summary>
public static class OpenTelemetryServiceCollectionExtensions
{
    /// <summary>
    /// Adds OpenTelemetry instrumentation for WebSpark.HttpClientUtility services.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="configureTracing">Optional action to configure additional tracing options.</param>
    /// <returns>The service collection for method chaining.</returns>
    public static IServiceCollection AddWebSparkOpenTelemetry(
        this IServiceCollection services,
        Action<TracerProviderBuilder>? configureTracing = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        // The resource (service.name and friends) belongs to the host application, so the library
        // only adds its own sources. Configure the resource in the application, for example
        // services.AddOpenTelemetry().ConfigureResource(r => r.AddService("my-service")).
        services.AddOpenTelemetry()
            .WithTracing(tracerBuilder =>
            {
                tracerBuilder
                    .AddSource(OpenTelemetryHttpRequestResultService.ActivitySourceName)
                    .AddSource(OpenTelemetryHttpClientService.ActivitySourceName)
                    .AddHttpClientInstrumentation(options =>
                    {
                        // Configure HTTP client instrumentation
                        options.RecordException = true;
                        options.FilterHttpRequestMessage = (request) =>
                        {
                            // Filter out health checks and other noise
                            var uri = request.RequestUri?.ToString() ?? string.Empty;
                            return !uri.Contains("/health") && !uri.Contains("/ping");
                        };
                        options.EnrichWithHttpRequestMessage = (activity, request) =>
                        {
                            // Add correlation ID from headers if available
                            if (request.Headers.TryGetValues("X-Correlation-ID", out var correlationIds))
                            {
                                activity.SetTag("correlation.id", correlationIds.FirstOrDefault());
                            }
                        };
                        options.EnrichWithHttpResponseMessage = (activity, response) =>
                        {
                            // Add response size information
                            if (response.Content.Headers.ContentLength.HasValue)
                            {
                                activity.SetTag("http.response.size", response.Content.Headers.ContentLength.Value);
                            }
                        };
                    });

                // Allow additional configuration
                configureTracing?.Invoke(tracerBuilder);
            });

        return services;
    }

    /// <summary>
    /// Records a span for each request sent through <see cref="IHttpRequestResultService"/>.
    /// </summary>
    /// <remarks>
    /// Call it after <c>AddHttpClientUtility</c>: it wraps the service registered there, so caching,
    /// resilience and authentication keep working. If nothing is registered yet, the library is
    /// registered with its defaults first.
    /// </remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The service collection for method chaining.</returns>
    public static IServiceCollection AddWebSparkHttpRequestResultServiceWithOpenTelemetry(
        this IServiceCollection services) =>
        Wrap<IHttpRequestResultService, OpenTelemetryHttpRequestResultService>(services);

    /// <summary>
    /// Records a span for each request sent through <see cref="IHttpClientService"/>.
    /// </summary>
    /// <remarks>
    /// Call it after <c>AddHttpClientUtility</c>: it wraps the service registered there. If nothing is
    /// registered yet, the library is registered with its defaults first.
    /// </remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The service collection for method chaining.</returns>
    public static IServiceCollection AddWebSparkHttpClientServiceWithOpenTelemetry(
        this IServiceCollection services) =>
        Wrap<IHttpClientService, OpenTelemetryHttpClientService>(services);

    private static IServiceCollection Wrap<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TWrapper>(
        IServiceCollection services)
        where TService : class
        where TWrapper : class, TService
    {
        ArgumentNullException.ThrowIfNull(services);

        var inner = FindInner();
        if (inner is null)
        {
            services.AddHttpClientUtility();
            inner = FindInner()!;
        }

        // Called twice: one span per request is enough.
        if (inner.ImplementationFactory?.Target is Wrapper<TService, TWrapper>)
        {
            return services;
        }

        services.Remove(inner);
        services.Add(ServiceDescriptor.Describe(typeof(TService), new Wrapper<TService, TWrapper>(inner).Create, inner.Lifetime));
        return services;

        ServiceDescriptor? FindInner() =>
            services.LastOrDefault(static d => d.ServiceType == typeof(TService) && !d.IsKeyedService);
    }

    /// <summary>Creates the wrapper around whatever the original registration produces.</summary>
    private sealed class Wrapper<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TWrapper>(ServiceDescriptor inner)
        where TService : class
        where TWrapper : class, TService
    {
        public object Create(IServiceProvider provider)
        {
            var service = inner.ImplementationInstance
                ?? inner.ImplementationFactory?.Invoke(provider)
                ?? ActivatorUtilities.CreateInstance(provider, inner.ImplementationType!);

            return ActivatorUtilities.CreateInstance<TWrapper>(provider, (TService)service);
        }
    }

    /// <summary>
    /// Configures OpenTelemetry with common exporters for development and production scenarios.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="environment">The hosting environment for conditional configuration.</param>
    /// <param name="otlpEndpoint">Optional OTLP endpoint for OpenTelemetry Protocol export (supports Jaeger, Zipkin, and other OTLP-compatible systems).</param>
    /// <returns>The service collection for method chaining.</returns>
    public static IServiceCollection AddWebSparkOpenTelemetryWithExporters(
        this IServiceCollection services,
        IHostEnvironment environment,
        string? otlpEndpoint = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddWebSparkOpenTelemetry(tracerBuilder =>
        {
            if (environment.IsDevelopment())
            {
                // In development, use console exporter for easy debugging
                tracerBuilder.AddConsoleExporter();
            }

            // Add OTLP exporter if endpoint is provided
            // OTLP supports multiple backends including Jaeger, Zipkin, and others
            if (!string.IsNullOrEmpty(otlpEndpoint))
            {
                tracerBuilder.AddOtlpExporter(options =>
                {
                    options.Endpoint = new Uri(otlpEndpoint);
                    // Additional configuration can be added here for headers, timeout, etc.
                });
            }

            // In-memory exporter removed (moved to test projects only)
            // For development, use Console or OTLP exporter instead
        });

        return services;
    }
}
