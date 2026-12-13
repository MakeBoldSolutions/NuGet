using System.Globalization;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Polly;
using WebSpark.HttpClientUtility.Authentication;
using WebSpark.HttpClientUtility.BatchExecution;
using WebSpark.HttpClientUtility.ClientService;
using WebSpark.HttpClientUtility.RequestResult;
using WebSpark.HttpClientUtility.StringConverter;
using WebSpark.HttpClientUtility.Utilities.Logging;

namespace WebSpark.HttpClientUtility;

/// <summary>
/// Configuration options for HttpClientUtility services.
/// </summary>
public class HttpClientUtilityOptions
{
    /// <summary>
/// Enable response caching. Default is false.
    /// </summary>
    public bool EnableCaching { get; set; } = false;

    /// <summary>
    /// Adds a retry and circuit-breaker pipeline (Microsoft.Extensions.Http.Resilience) to the
    /// library's <see cref="HttpClient"/>. Default is false.
 /// </summary>
    public bool EnableResilience { get; set; } = false;

    /// <summary>
    /// Enables resilience with Microsoft's standard handler instead of the library's retry and
    /// circuit breaker. The standard handler adds a concurrency limiter, a total timeout (30 seconds)
    /// and a per-attempt timeout (10 seconds).
    /// </summary>
    /// <remarks>
    /// <see cref="ResilienceOptions"/> supplies the retry count, retry delay, attempt timeout and
    /// <see cref="HttpRequestResultPollyOptions.RetryUnsafeHttpMethods"/>; the circuit breaker keeps
    /// Microsoft's defaults. <paramref name="configure"/> runs last and wins.
    /// </remarks>
    /// <param name="configure">Optional changes to the standard handler's options.</param>
    public void UseStandardResilience(Action<HttpStandardResilienceOptions>? configure = null)
    {
        EnableResilience = true;
        StandardResilience = configure ?? (static _ => { });
    }

    /// <summary>Set when <see cref="UseStandardResilience"/> was called.</summary>
    internal Action<HttpStandardResilienceOptions>? StandardResilience { get; private set; }

    /// <summary>
    /// Enable telemetry tracking for HTTP requests. Default is true.
  /// </summary>
    public bool EnableTelemetry { get; set; } = true;

    /// <summary>
    /// Retry and circuit-breaker settings. Only used if EnableResilience is true.
  /// </summary>
    public HttpRequestResultPollyOptions ResilienceOptions { get; set; } = new()
    {
        MaxRetryAttempts = 3,
        RetryDelay = TimeSpan.FromSeconds(1),
      CircuitBreakerThreshold = 5,
        CircuitBreakerDuration = TimeSpan.FromSeconds(30)
    };

    /// <summary>
    /// Use Newtonsoft.Json for serialization. Default is false (uses System.Text.Json).
    /// </summary>
    public bool UseNewtonsoftJson { get; set; } = false;

    /// <summary>
    /// Enables batch execution orchestration services.
    /// </summary>
    public bool EnableBatchExecution { get; set; } = false;

    /// <summary>
    /// Names of query parameters that hold secrets in the APIs you call, beyond the built-in ones
    /// (such as <c>api_key</c>, <c>token</c> and <c>appid</c>). Their values are redacted in logs and
    /// traces for the whole process.
    /// </summary>
    public IList<string> SensitiveQueryParameters { get; } = [];
}

/// <summary>
/// Extension methods for registering HttpClientUtility services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds HttpClientUtility services with default configuration.
    /// This includes basic HTTP client functionality with optional telemetry.
 /// </summary>
    /// <param name="services">The service collection</param>
    /// <returns>The service collection for chaining</returns>
    public static IServiceCollection AddHttpClientUtility(this IServiceCollection services)
    {
        return services.AddHttpClientUtility(options => { });
    }

    /// <summary>
    /// The name of the <see cref="HttpClient"/> the library sends requests through. Call
    /// <c>services.AddHttpClient(ServiceCollectionExtensions.HttpClientName)</c> to configure the same
    /// client from elsewhere; configuration added that way composes with the library's own.
    /// </summary>
    public const string HttpClientName = "WebSparkHttpClient";

    /// <summary>
    /// The name of the resilience pipeline added to <see cref="HttpClientName"/> when
    /// <see cref="HttpClientUtilityOptions.EnableResilience"/> is set.
    /// </summary>
    public const string ResiliencePipelineName = "WebSparkResilience";

    /// <summary>
    /// Adds HttpClientUtility services with custom configuration.
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <param name="configure">Configuration action for options</param>
    /// <returns>The service collection for chaining</returns>
    /// <example>
    /// <code>
    /// services.AddHttpClientUtility(options =>
    /// {
    ///     options.EnableCaching = true;
    ///     options.EnableResilience = true;
    ///     options.ResilienceOptions.MaxRetryAttempts = 5;
    /// });
    /// </code>
    /// </example>
    public static IServiceCollection AddHttpClientUtility(
        this IServiceCollection services,
        Action<HttpClientUtilityOptions> configure)
    {
        return services.AddHttpClientUtility(configure, configureClient: null);
    }

    /// <summary>
    /// Adds HttpClientUtility services with custom configuration and access to the underlying
    /// <see cref="IHttpClientBuilder"/>.
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <param name="configure">Configuration action for options</param>
    /// <param name="configureClient">
    /// Optional configuration of the library's <see cref="HttpClient"/> pipeline. Handlers added here
    /// run inside the library's resilience handler, once per attempt, and outside authentication, so a
    /// retry handler added here sends current credentials on every attempt.
    /// </param>
    /// <returns>The service collection for chaining</returns>
    /// <example>
    /// <code>
    /// services.AddHttpClientUtility(
    ///     options => options.EnableResilience = true,
    ///     client => client.AddHttpMessageHandler&lt;MyAuditHandler&gt;());
    /// </code>
    /// </example>
    public static IServiceCollection AddHttpClientUtility(
        this IServiceCollection services,
        Action<HttpClientUtilityOptions> configure,
        Action<IHttpClientBuilder>? configureClient)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new HttpClientUtilityOptions();
        var configuration = TryGetExistingConfiguration(services);

        if (configuration is not null)
        {
            ApplyResilienceOptionsFromConfiguration(configuration, options);
        }

        configure(options);

        // Validate configuration options before proceeding
        ValidateOptions(options);

        LoggingUtility.AddSensitiveParameters([.. options.SensitiveQueryParameters]);

        // Expose the effective options (after configuration binding and the configure callback).
        services.TryAddSingleton(options);

        services.AddHttpClient();

        // The transport layer: cross-cutting HTTP behavior runs as handlers on the named client, so
        // it sees every attempt and composes with handlers added by the application.
        var clientBuilder = services.AddHttpClient(HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(100));

        // Add the library's handlers once, even if this method is called more than once.
        if (!services.Any(static d => d.ServiceType == typeof(HttpClientPipelineMarker)))
        {
            services.AddSingleton<HttpClientPipelineMarker>();

            // Outermost: resilience (one pipeline per client name, shared across DI scopes).
            if (options.EnableResilience)
            {
                if (options.StandardResilience is { } configureStandard)
                {
                    AddStandardResilience(clientBuilder, options.ResilienceOptions, configureStandard);
                }
                else
                {
                    AddResilience(clientBuilder, options.ResilienceOptions);
                }
            }

            // Innermost, after every handler the application adds now or later, so that any retry
            // handler runs outside it and each attempt carries current credentials.
            services.PostConfigure<HttpClientFactoryOptions>(HttpClientName, static factory =>
                factory.HttpMessageHandlerBuilderActions.Add(static builder =>
                    builder.AdditionalHandlers.Add(new AuthenticationHandler())));
        }

        configureClient?.Invoke(clientBuilder);

        // Register IConfiguration if not present (for test scenarios)
        services.TryAddSingleton<IConfiguration>(sp => new ConfigurationBuilder().Build());

        // Register JSON converter
        if (options.UseNewtonsoftJson)
        {
            services.TryAddSingleton<IStringConverter, NewtonsoftJsonStringConverter>();
        }
        else
        {
            services.TryAddSingleton<IStringConverter, SystemJsonStringConverter>();
        }

        // Register base services
        services.TryAddScoped<IHttpClientService, HttpClientService>();

        services.TryAddScoped<HttpRequestResultService>(sp =>
        {
            var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
            var logger = sp.GetRequiredService<ILogger<HttpRequestResultService>>();
            var configuration = sp.GetRequiredService<IConfiguration>();
            return new HttpRequestResultService(logger, configuration, httpClientFactory.CreateClient(HttpClientName));
        });

        if (options.EnableCaching)
        {
            services.AddHybridCache();
        }

        // The result layer: request building and deserialization, wrapped by result-level features.
        services.AddScoped<IHttpRequestResultService>(provider =>
        {
            IHttpRequestResultService service = provider.GetRequiredService<HttpRequestResultService>();

            if (options.EnableCaching)
            {
                service = new HttpRequestResultServiceCache(
                    service,
                    provider.GetRequiredService<ILogger<HttpRequestResultServiceCache>>(),
                    provider.GetRequiredService<HybridCache>());
            }

            // Outermost: total duration, including cache lookups and every resilience attempt.
            if (options.EnableTelemetry)
            {
                service = new HttpRequestResultServiceTelemetry(
                    provider.GetRequiredService<ILogger<HttpRequestResultServiceTelemetry>>(),
                    service);
            }

            return service;
        });

        if (options.EnableBatchExecution)
        {
            services.TryAddScoped<ITemplateSubstitutionService, TemplateSubstitutionService>();
            services.TryAddScoped<IBatchExecutionService, BatchExecutionService>();
            services.TryAddScoped<BatchStatisticsCollector>();
        }

        return services;
    }

    /// <summary>
    /// Adds the library's retry and circuit-breaker pipeline to the client.
    /// </summary>
    /// <remarks>
    /// Retries use exponential backoff with jitter, starting at <c>RetryDelay</c>, and act on
    /// transient status codes (408, 429, 5xx) as well as network errors and timeouts. A
    /// <c>Retry-After</c> header takes precedence. The breaker opens when every one of at least
    /// <c>CircuitBreakerThreshold</c> calls to a host in a 30-second window fails. The underlying
    /// strategy requires a threshold of at least 2 and a break of at least 500 ms, so smaller values
    /// are raised to those minimums.
    /// </remarks>
    private static void AddResilience(IHttpClientBuilder clientBuilder, HttpRequestResultPollyOptions resilience)
    {
        var minimumThroughput = Math.Max(2, resilience.CircuitBreakerThreshold);
        var breakDuration = resilience.CircuitBreakerDuration < TimeSpan.FromMilliseconds(500)
            ? TimeSpan.FromMilliseconds(500)
            : resilience.CircuitBreakerDuration;

        clientBuilder.AddResilienceHandler(ResiliencePipelineName, pipeline =>
        {
            if (resilience.MaxRetryAttempts > 0)
            {
                var retry = new HttpRetryStrategyOptions();
                ApplyRetryOptions(retry, resilience);
                TrackRetries(retry);
                pipeline.AddRetry(retry);
            }

            pipeline.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
            {
                FailureRatio = 1.0,
                MinimumThroughput = minimumThroughput,
                SamplingDuration = TimeSpan.FromSeconds(30),
                BreakDuration = breakDuration,
            });

            if (resilience.AttemptTimeout is { } attemptTimeout)
            {
                pipeline.AddTimeout(attemptTimeout);
            }
        })
        // One pipeline, and so one circuit, per host: an outage at one API must not block another.
        .SelectPipelineByAuthority();
    }

    /// <summary>
    /// Adds Microsoft's standard resilience handler, with the library's retry settings.
    /// </summary>
    private static void AddStandardResilience(
        IHttpClientBuilder clientBuilder,
        HttpRequestResultPollyOptions resilience,
        Action<HttpStandardResilienceOptions> configure)
    {
        clientBuilder.AddStandardResilienceHandler(options =>
        {
            ApplyRetryOptions(options.Retry, resilience);

            if (resilience.AttemptTimeout is { } attemptTimeout)
            {
                options.AttemptTimeout.Timeout = attemptTimeout;

                // The handler requires the window to be at least twice the attempt timeout, and the
                // total to exceed one attempt.
                options.CircuitBreaker.SamplingDuration = Max(options.CircuitBreaker.SamplingDuration, attemptTimeout * 2);
                options.TotalRequestTimeout.Timeout = Max(options.TotalRequestTimeout.Timeout, attemptTimeout * 2);
            }

            configure(options);
            TrackRetries(options.Retry);
        })
        .SelectPipelineByAuthority();

        static TimeSpan Max(TimeSpan left, TimeSpan right) => left > right ? left : right;
    }

    private static void ApplyRetryOptions(HttpRetryStrategyOptions retry, HttpRequestResultPollyOptions resilience)
    {
        retry.Delay = resilience.RetryDelay;
        retry.BackoffType = DelayBackoffType.Exponential;
        retry.UseJitter = true;

        if (resilience.MaxRetryAttempts > 0)
        {
            retry.MaxRetryAttempts = resilience.MaxRetryAttempts;
        }
        else
        {
            // The strategy does not accept zero attempts, so nothing is ever considered retryable.
            retry.ShouldHandle = static _ => new ValueTask<bool>(false);
        }

        if (!resilience.RetryUnsafeHttpMethods)
        {
            retry.DisableForUnsafeHttpMethods();
        }
    }

    private static void TrackRetries(HttpRetryStrategyOptions retry)
    {
        var onRetry = retry.OnRetry;
        retry.OnRetry = args =>
        {
            // The same request message is sent again, so the count travels with it back to the
            // service, which reports it as RequestContext["RetryCount"].
            RetryTracking.RecordRetry(args.Context.GetRequestMessage());
            return onRetry is null ? default : onRetry(args);
        };
    }

    /// <summary>
    /// Marks that the library's handlers are already on the client, so a second registration call
    /// does not stack a second resilience handler.
    /// </summary>
    private sealed class HttpClientPipelineMarker;

    private static IConfiguration? TryGetExistingConfiguration(IServiceCollection services)
    {
        var descriptor = services.LastOrDefault(static d => d.ServiceType == typeof(IConfiguration));
        if (descriptor?.ImplementationInstance is IConfiguration configuration)
        {
            return configuration;
        }

        // WebApplicationBuilder and HostApplicationBuilder register IConfiguration as a factory, which
        // cannot be resolved yet, but also register the context that holds the same configuration.
        var context = services.LastOrDefault(static d => d.ServiceType == typeof(HostBuilderContext));
        return (context?.ImplementationInstance as HostBuilderContext)?.Configuration;
    }

    private static void ApplyResilienceOptionsFromConfiguration(
        IConfiguration configuration,
        HttpClientUtilityOptions options)
    {
        var section = configuration.GetSection("HttpRequestResultPollyOptions");
        if (!section.Exists())
        {
            return;
        }

        var resilience = options.ResilienceOptions;

        if (int.TryParse(section["MaxRetryAttempts"], out var maxRetryAttempts))
        {
            resilience.MaxRetryAttempts = maxRetryAttempts;
        }

        if (int.TryParse(section["CircuitBreakerThreshold"], out var circuitBreakerThreshold))
        {
            resilience.CircuitBreakerThreshold = circuitBreakerThreshold;
        }

        var retryDelay = section["RetryDelay"];
        if (!string.IsNullOrWhiteSpace(retryDelay) && TimeSpan.TryParse(retryDelay, out var parsedRetryDelay))
        {
            resilience.RetryDelay = parsedRetryDelay;
        }

        var circuitBreakerDuration = section["CircuitBreakerDuration"];
        if (!string.IsNullOrWhiteSpace(circuitBreakerDuration) && TimeSpan.TryParse(circuitBreakerDuration, out var parsedCircuitBreakerDuration))
        {
            resilience.CircuitBreakerDuration = parsedCircuitBreakerDuration;
        }

        if (bool.TryParse(section["RetryUnsafeHttpMethods"], out var retryUnsafeHttpMethods))
        {
            resilience.RetryUnsafeHttpMethods = retryUnsafeHttpMethods;
        }

        if (TimeSpan.TryParse(section["AttemptTimeout"], CultureInfo.InvariantCulture, out var attemptTimeout))
        {
            resilience.AttemptTimeout = attemptTimeout;
        }

        // Legacy compatibility aliases from HttpClientDecoratorPattern.
        if (double.TryParse(
            section["RetryDelaySeconds"],
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var retryDelaySeconds))
        {
            resilience.RetryDelay = TimeSpan.FromSeconds(retryDelaySeconds);
        }

        if (double.TryParse(
            section["CircuitBreakerDurationSeconds"],
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var circuitBreakerDurationSeconds))
        {
            resilience.CircuitBreakerDuration = TimeSpan.FromSeconds(circuitBreakerDurationSeconds);
        }
    }

    /// <summary>
    /// Adds HttpClientUtility services with caching enabled. Each request opts in by setting
    /// <see cref="HttpRequestResultBase.CacheDurationMinutes"/>.
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <returns>The service collection for chaining</returns>
    public static IServiceCollection AddHttpClientUtilityWithCaching(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.AddHttpClientUtility(static options => options.EnableCaching = true);
    }

    /// <summary>
    /// Adds HttpClientUtility services with resilience enabled.
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <param name="maxRetries">Maximum number of retry attempts</param>
    /// <param name="retryDelaySeconds">Delay between retries in seconds</param>
    /// <returns>The service collection for chaining</returns>
    public static IServiceCollection AddHttpClientUtilityWithResilience(
        this IServiceCollection services,
   int maxRetries = 3,
        double retryDelaySeconds = 1)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.AddHttpClientUtility(options =>
 {
            options.EnableResilience = true;
     options.ResilienceOptions.MaxRetryAttempts = maxRetries;
     options.ResilienceOptions.RetryDelay = TimeSpan.FromSeconds(retryDelaySeconds);
   options.EnableTelemetry = true;
});
    }

    /// <summary>
    /// Adds HttpClientUtility services with both caching and resilience enabled.
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <returns>The service collection for chaining</returns>
    public static IServiceCollection AddHttpClientUtilityWithAllFeatures(
  this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.AddHttpClientUtility(options =>
  {
     options.EnableCaching = true;
            options.EnableResilience = true;
   options.EnableTelemetry = true;
 });
    }

    /// <summary>
    /// Validates the HttpClientUtilityOptions configuration.
    /// </summary>
    /// <param name="options">The options to validate</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when configuration values are invalid</exception>
    private static void ValidateOptions(HttpClientUtilityOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.EnableResilience)
        {
            var resilience = options.ResilienceOptions;
            ArgumentNullException.ThrowIfNull(resilience, nameof(options.ResilienceOptions));

            if (resilience.MaxRetryAttempts < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(resilience.MaxRetryAttempts),
                    resilience.MaxRetryAttempts,
                    "MaxRetryAttempts must be non-negative.");
            }

            if (resilience.MaxRetryAttempts > 20)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(resilience.MaxRetryAttempts),
                    resilience.MaxRetryAttempts,
                    "MaxRetryAttempts cannot exceed 20 to prevent excessive retry loops.");
            }

            if (resilience.RetryDelay < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(resilience.RetryDelay),
                    resilience.RetryDelay,
                    "RetryDelay must be non-negative.");
            }

            if (resilience.RetryDelay > TimeSpan.FromMinutes(5))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(resilience.RetryDelay),
                    resilience.RetryDelay,
                    "RetryDelay cannot exceed 5 minutes to prevent excessive wait times.");
            }

            if (resilience.AttemptTimeout is { } attemptTimeout && attemptTimeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(resilience.AttemptTimeout),
                    attemptTimeout,
                    "AttemptTimeout must be positive, or null for no limit.");
            }

            if (resilience.CircuitBreakerThreshold <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(resilience.CircuitBreakerThreshold),
                    resilience.CircuitBreakerThreshold,
                    "CircuitBreakerThreshold must be positive.");
            }

            if (resilience.CircuitBreakerDuration < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(resilience.CircuitBreakerDuration),
                    resilience.CircuitBreakerDuration,
                    "CircuitBreakerDuration must be non-negative.");
            }

            if (resilience.CircuitBreakerDuration > TimeSpan.FromHours(1))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(resilience.CircuitBreakerDuration),
                    resilience.CircuitBreakerDuration,
                    "CircuitBreakerDuration cannot exceed 1 hour to prevent prolonged service outages.");
            }
        }
    }
}
