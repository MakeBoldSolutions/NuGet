using System.Net;
using Microsoft.Extensions.DependencyInjection;
using WebSpark.HttpClientUtility.RequestResult;
using WebSpark.HttpClientUtility.Testing;
using WebSpark.HttpClientUtility.Testing.Fakes;

namespace WebSpark.HttpClientUtility.Test.Testing;

/// <summary>
/// Tests for the published test helpers. They matter because consumers use these fakes to prove
/// their own retry and caching behavior.
/// </summary>
[TestClass]
public class FakeHttpResponseHandlerTests
{
    private const string Url = "https://api.test.local/api/weather";

    public sealed class Weather
    {
        public int Temp { get; set; }
    }

    [TestMethod]
    public async Task ThenOnNextRequest_ReturnsConfiguredResponsesInOrder_ThenRepeatsTheLast()
    {
        // Arrange
        var fake = new FakeHttpResponseHandler();
        fake.ForRequest("/api/weather")
            .RespondWith(HttpStatusCode.ServiceUnavailable)
            .ThenOnNextRequest()
            .RespondWith(HttpStatusCode.ServiceUnavailable)
            .ThenOnNextRequest()
            .RespondWith(HttpStatusCode.OK, new Weather { Temp = 65 });
        using var client = new HttpClient(fake);

        // Act
        var statuses = new List<HttpStatusCode>();
        string? lastBody = null;
        for (var i = 0; i < 4; i++)
        {
            using var response = await client.GetAsync(Url);
            statuses.Add(response.StatusCode);
            lastBody = await response.Content.ReadAsStringAsync();
        }

        // Assert
        CollectionAssert.AreEqual(
            new[] { HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK, HttpStatusCode.OK },
            statuses);
        StringAssert.Contains(lastBody, "65");
    }

    [TestMethod]
    public async Task RespondWith_SameConfigurationUsedTwice_ReturnsReadableContentEachTime()
    {
        // Arrange: each response is disposed by its caller, as the library does.
        var fake = new FakeHttpResponseHandler();
        fake.ForRequest("/api/weather").RespondWith(HttpStatusCode.OK, new Weather { Temp = 65 });
        using var client = new HttpClient(fake);

        // Act
        string first;
        using (var response = await client.GetAsync(Url))
        {
            first = await response.Content.ReadAsStringAsync();
        }

        string second;
        using (var response = await client.GetAsync(Url))
        {
            second = await response.Content.ReadAsStringAsync();
        }

        // Assert
        Assert.AreEqual(first, second);
        StringAssert.Contains(second, "65");
    }

    [TestMethod]
    public async Task UseFakeHttpResponseHandler_RunsTheLibraryPipelineAgainstTheFake()
    {
        // Arrange: the library's real registration, including resilience; only the network is fake.
        var fake = new FakeHttpResponseHandler();
        fake.ForRequest("/api/weather")
            .RespondWith(HttpStatusCode.ServiceUnavailable)
            .ThenOnNextRequest()
            .RespondWith(HttpStatusCode.OK, new Weather { Temp = 65 });

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpClientUtility(options =>
        {
            options.EnableResilience = true;
            options.ResilienceOptions.MaxRetryAttempts = 2;
            options.ResilienceOptions.RetryDelay = TimeSpan.FromMilliseconds(1);
        });
        services.UseFakeHttpResponseHandler(fake);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();

        // Act
        var result = await service.HttpSendRequestResultAsync(new HttpRequestResult<Weather> { RequestPath = Url });

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, result.StatusCode);
        Assert.AreEqual(65, result.ResponseResults?.Temp);
        fake.VerifyRequestCount("/api/weather", Times.Exactly(2));
    }
}
