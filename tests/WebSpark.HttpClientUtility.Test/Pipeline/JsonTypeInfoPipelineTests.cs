using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WebSpark.HttpClientUtility.RequestResult;

namespace WebSpark.HttpClientUtility.Test.Pipeline;

/// <summary>
/// The JsonTypeInfo overloads must read responses (and cache them) with the supplied metadata only.
/// <see cref="Opaque"/> can be read only by a converter registered on the source-generated context,
/// so any reflection-based path loses its value or throws.
/// </summary>
[TestClass]
public class JsonTypeInfoPipelineTests
{
    private const string Url = "https://api.test.local/opaque/1";

    private static ServiceProvider BuildProvider(StubPrimaryHandler stub, bool caching = false, Dictionary<string, string?>? settings = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings ?? []).Build());
        services.AddHttpClientUtility(options => options.EnableCaching = caching);
        services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => stub));
        return services.BuildServiceProvider();
    }

    private static async Task<HttpRequestResult<Opaque>> SendAsync(ServiceProvider provider, int cacheMinutes = 0)
    {
        await using var scope = provider.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();
        return await service.HttpSendRequestResultAsync(
            new HttpRequestResult<Opaque> { RequestPath = Url, CacheDurationMinutes = cacheMinutes },
            OpaqueJsonContext.Default.Opaque);
    }

    [TestMethod]
    public async Task JsonTypeInfo_BufferedResponse_IsReadWithTheSuppliedMetadata()
    {
        // Arrange
        var stub = new StubPrimaryHandler().ThenJson("""{"s":42}""");
        await using var provider = BuildProvider(stub);

        // Act
        var result = await SendAsync(provider);

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, result.StatusCode);
        Assert.AreEqual(42, result.ResponseResults?.Reveal());
    }

    [TestMethod]
    public async Task JsonTypeInfo_StreamedResponse_IsReadWithTheSuppliedMetadata()
    {
        // Arrange: a 4-byte threshold forces the streaming path.
        var stub = new StubPrimaryHandler().ThenJson("""{"s":42}""");
        await using var provider = BuildProvider(stub, settings: new() { ["HttpClient:StreamingThreshold"] = "4" });

        // Act
        var result = await SendAsync(provider);

        // Assert
        Assert.AreEqual(42, result.ResponseResults?.Reveal());
    }

    [TestMethod]
    public async Task JsonTypeInfo_CachedResponse_RoundTripsWithTheSuppliedMetadata()
    {
        // Arrange
        var stub = new StubPrimaryHandler().ThenJson("""{"s":42}""");
        await using var provider = BuildProvider(stub, caching: true);

        // Act
        var first = await SendAsync(provider, cacheMinutes: 5);
        var second = await SendAsync(provider, cacheMinutes: 5);

        // Assert
        Assert.AreEqual(1, stub.CallCount, "The second call should be served from the cache.");
        Assert.AreEqual(42, first.ResponseResults?.Reveal());
        Assert.AreEqual(42, second.ResponseResults?.Reveal(), "The cached value must be written and read with the supplied metadata.");
        Assert.AreNotSame(first.ResponseResults, second.ResponseResults, "Each caller should get its own copy.");
        Assert.AreEqual(true, second.RequestContext.GetValueOrDefault("CacheHit"));
    }

    [TestMethod]
    public async Task JsonTypeInfo_NullArguments_Throw()
    {
        await using var provider = BuildProvider(new StubPrimaryHandler());
        var service = provider.CreateScope().ServiceProvider.GetRequiredService<IHttpRequestResultService>();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            service.HttpSendRequestResultAsync(new HttpRequestResult<Opaque> { RequestPath = Url }, (System.Text.Json.Serialization.Metadata.JsonTypeInfo<Opaque>)null!));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            service.HttpSendRequestResultAsync((HttpRequestResult<Opaque>)null!, OpaqueJsonContext.Default.Opaque));
    }
}

/// <summary>A type reflection-based JSON cannot round-trip: no public state, no parameterless constructor.</summary>
public sealed class Opaque(int secret)
{
    private readonly int _secret = secret;

    public int Reveal() => _secret;
}

public sealed class OpaqueConverter : JsonConverter<Opaque>
{
    public override Opaque Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return new Opaque(document.RootElement.GetProperty("s").GetInt32());
    }

    public override void Write(Utf8JsonWriter writer, Opaque value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("s", value.Reveal());
        writer.WriteEndObject();
    }
}

[JsonSourceGenerationOptions(Converters = [typeof(OpaqueConverter)])]
[JsonSerializable(typeof(Opaque))]
public partial class OpaqueJsonContext : JsonSerializerContext;
