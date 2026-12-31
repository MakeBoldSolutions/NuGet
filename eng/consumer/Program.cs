using System.Net;
using System.Reflection;
using System.Text.Json;
using ApiTestSpark;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WebSpark.Bootswatch;
using WebSpark.Bootswatch.Provider;
using WebSpark.Bootswatch.Services;
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.Crawler;
using WebSpark.HttpClientUtility.OpenTelemetry;
using WebSpark.HttpClientUtility.RequestResult;
using WebSpark.HttpClientUtility.Testing;
using WebSpark.HttpClientUtility.Testing.Fakes;
using WebSpark.TaskListProcessor.Core;

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
    Console.WriteLine($"PASS: {description}");
}

var suiteVersion = Assembly.GetExecutingAssembly().GetName().Version;
using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(args.Single()));
var expectedCommit = manifest.RootElement.GetProperty("packages")[0].GetProperty("commit").GetString();
var assemblies = new[] {
    typeof(WebSpark.Barcode.BarcodeGenerator).Assembly,
    typeof(ApiTestSparkExtensions).Assembly,
    typeof(HttpRequestResult<>).Assembly,
    typeof(ISiteCrawler).Assembly,
    typeof(OpenTelemetryServiceCollectionExtensions).Assembly,
    typeof(FakeHttpResponseHandler).Assembly,
    typeof(BootswatchStyleProvider).Assembly,
    typeof(WebSpark.Slurper.SlurperFactory).Assembly,
    typeof(TaskListProcessorEnhanced).Assembly,
    typeof(WebSpark.PrismSpark.Prism).Assembly,
    typeof(WebSpark.TailwindThemes.TailwindThemeCatalog).Assembly,
    typeof(WebSpark.DataSpark.CsvLoader).Assembly
};
Check(assemblies.Select(a => a.GetName().Name).Distinct().Count() == 12, "Twelve separate package assemblies load");
Check(assemblies.All(a => a.GetName().Version == suiteVersion), "All assembly versions match the suite");
Check(assemblies.All(a => a.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.EndsWith("+" + expectedCommit) == true), "Packed assemblies match the source commit in the release manifest");

var apiAssembly = typeof(ApiTestSparkExtensions).Assembly;
var resources = apiAssembly.GetManifestResourceNames();
using var indexStream = apiAssembly.GetManifestResourceStream("ApiTestSpark.build.index.html");
Check(indexStream is not null, "The packed API workbench contains its embedded HTML shell");
using var indexReader = new StreamReader(indexStream!);
Check((await indexReader.ReadToEndAsync()).Contains("/api-test-spark/assets/"), "Embedded HTML uses the package mount path");
Check(resources.Any(name => name.StartsWith("ApiTestSpark.build.assets.") && name.EndsWith(".js")), "The packed API workbench contains JavaScript assets");

var network = new FakeHttpResponseHandler();
network.ForRequest("/api/check").RespondWith(HttpStatusCode.OK, new Payload(7));
network.ForRequest("/api/5.json").RespondWith(HttpStatusCode.ServiceUnavailable);
var services = new ServiceCollection();
services.AddLogging();
services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
services.AddHttpClientUtility(options => options.EnableResilience = false);
services.AddWebSparkOpenTelemetry();
services.AddWebSparkHttpRequestResultServiceWithOpenTelemetry();
services.UseFakeHttpResponseHandler(network);
services.AddHttpClientCrawler();
await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();
var http = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();
var response = await http.HttpSendRequestResultAsync(new HttpRequestResult<Payload> { RequestPath = "https://synthetic.example.test/api/check" });
Check(response.StatusCode == HttpStatusCode.OK && response.ResponseResults?.Value == 7, "HTTP, tracing and testing packages cooperate against a fake network");
Check(scope.ServiceProvider.GetRequiredService<ISiteCrawler>() is not null, "Crawler services resolve alongside the HTTP pipeline");
var themes = await ActivatorUtilities.CreateInstance<BootswatchStyleProvider>(scope.ServiceProvider).GetSiteStylesAsync();
Check(themes.Any(theme => theme.name == "Yeti"), "Bootswatch works with the suite HTTP client and retains its offline fallback");
using var bundled = new ServiceCollection().AddLogging().AddBootswatchBundledThemes().BuildServiceProvider();
Check(bundled.GetRequiredService<StyleCache>().GetStyle("Darkly").cssCdn?.StartsWith("/_content/WebSpark.Bootswatch/themes/darkly/") == true, "Bundled Bootswatch themes resolve to local files without HTTP services");
Check(WebSpark.TailwindThemes.TailwindThemeCatalog.Find("gazette")?.Url.StartsWith("/_content/WebSpark.TailwindThemes/themes/gazette/") == true, "Tailwind themes resolve to local files");
var pivot = WebSpark.DataSpark.CsvLoader.Parse("Team,Score\nRed,0\nRed,4\nBlue,3").Pivot(new() { Rows = ["Team"], Value = "Score", Aggregate = WebSpark.DataSpark.Aggregate.Average });
Check(pivot.RowTotals.SequenceEqual([3, 2]), "The packed DataSpark loads CSV data and pivots it");
var grouped = WebSpark.DataSpark.CsvLoader.Parse("Day,Score\n2025-01-31,1\n2025-03-01,2\n2025-03-09,4").Pivot(new() { Rows = ["Day"], Groupings = [WebSpark.DataSpark.PivotGrouping.ByDate("Day", WebSpark.DataSpark.DatePart.Month)], Filters = [WebSpark.DataSpark.DataFilter.DateRange("Day", new(2025, 3, 1), null)] });
Check(grouped.Rows.Count == 1 && grouped.Rows[0].Label == "2025-03" && grouped.GrandTotal == 2, "The packed DataSpark groups and filters dates");
var comparison = WebSpark.DataSpark.CsvLoader.Parse("Hours,Score\n1,2\n2,4\n3,6").Compare("Hours", "Score");
Check(WebSpark.DataSpark.CsvLoader.Parse("Team;Score\nRed;0\nBlue;3", new() { DetectDelimiter = true }).GetPage(new() { Search = "blue" }).MatchCount == 1, "The packed DataSpark detects the delimiter and returns a page");
Check(comparison.Correlation?.TrendLine?.Slope == 2, "The packed DataSpark compares two columns");
dynamic extracted = new WebSpark.Slurper.SlurperFactory().CreateJsonExtractor().Extract("{\"name\":\"Slurper\"}").First();
Check(extracted.name.ToString() == "Slurper", "The packed Slurper extracts dynamic JSON");
await using var processor = new TaskListProcessorEnhanced("package-consumer");
var result = await processor.ExecuteTaskAsync("synthetic-task", Task.FromResult(7));
Check(result.IsSuccessful, "The packed task processor executes a synthetic task successfully");



var highlighted = new WebSpark.PrismSpark.Highlighting.HtmlHighlighter().Highlight("public class Sample { }", WebSpark.PrismSpark.LanguageGrammars.CSharp, "csharp");
Check(highlighted.Contains("token") && highlighted.Contains("Sample"), "The packed PrismSpark highlights C# code");
var barcode = new WebSpark.Barcode.BarcodeGenerator().Generate("03600029145", new() { Symbology = WebSpark.Barcode.BarcodeSymbology.UpcA });
Check(barcode.Value == "036000291452" && barcode.ToSvg().Contains("<svg") && barcode.ToPng()[0] == 137, "The packed Barcode calculates check digits and renders SVG and PNG without native graphics");
Console.WriteLine($"Package consumer passed on {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}.");

public sealed record Payload(int Value);
