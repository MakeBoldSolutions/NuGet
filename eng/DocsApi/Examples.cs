using System.Net;
using MakeBoldSolutions.Documentation.Samples;
using ApiTestSpark;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WebSpark.Bootswatch;
using WebSpark.Bootswatch.Provider;
using WebSpark.Bootswatch.Services;
using WebSpark.DataSpark;
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.Crawler;
using WebSpark.HttpClientUtility.OpenTelemetry;
using WebSpark.HttpClientUtility.RequestResult;
using WebSpark.HttpClientUtility.Testing;
using WebSpark.HttpClientUtility.Testing.Fakes;
using WebSpark.TailwindThemes;
using WebSpark.TaskListProcessor.Core;
using WebSpark.TaskListProcessor.Extensions;
using WebSpark.TaskListProcessor.Models;

static class DocumentationExamples
{
    private static void Barcode()
    {
        #region barcode
        var generator = new WebSpark.Barcode.BarcodeGenerator();
        var barcode = generator.Generate("03600029145", new()
        {
            Symbology = WebSpark.Barcode.BarcodeSymbology.UpcA,
            ModuleSize = 3
        });
        var svg = barcode.ToSvg("Product barcode");
        var png = barcode.ToPng();
        // barcode.Value is "036000291452", including its calculated check digit.
        #endregion
        if (barcode.Value != "036000291452" || !svg.Contains("<svg") || png[0] != 137)
            throw new InvalidOperationException("Barcode documentation example failed.");
    }

    public static async Task VerifyAsync()
    {
        Barcode();
        foreach (var address in new[] { "127.0.0.1", "10.0.0.1", "169.254.169.254", "::1", "::ffff:127.0.0.1" })
            if (PublicNetworkOnly.IsPublic(IPAddress.Parse(address))) throw new InvalidOperationException("Private sample destination was allowed.");
        foreach (var address in new[] { "8.8.8.8", "2606:4700:4700::1111" })
            if (!PublicNetworkOnly.IsPublic(IPAddress.Parse(address))) throw new InvalidOperationException("Public sample destination was blocked.");
        await WorkbenchAsync();
        await HttpPipelineAsync();
        await ThemesAsync();
        BundledThemes();
        TailwindThemes();
        DataSpark();
        DataSparkCompare();
        DataSparkGroup();
        DataSparkPage();
        await TasksAsync();
        await TaskDefinitionsAsync();
        TaskServices();
        Slurper();
        var highlighted = new WebSpark.PrismSpark.Highlighting.HtmlHighlighter().Highlight("var answer = 42;", WebSpark.PrismSpark.LanguageGrammars.CSharp, "csharp");
        if (!highlighted.Contains("token")) throw new InvalidOperationException("PrismSpark highlighting failed.");
        Console.WriteLine("Documentation examples passed for all twelve packages without external network calls.");
    }

    static void Slurper()
    {
        #region slurper
        var factory = new WebSpark.Slurper.SlurperFactory();
        dynamic person = factory.CreateJsonExtractor()
            .Extract("{\"name\":\"Ada\",\"age\":37}").First();
        string name = person.name.ToString();
        #endregion
        if (name != "Ada") throw new InvalidOperationException("Slurper JSON example failed.");
    }

    static async Task WorkbenchAsync()
    {
        #region workbench
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddOpenApi();
        await using var app = builder.Build();
        app.MapOpenApi();
        app.MapGet("/sample", () => new { message = "Hello from your API" });
        app.MapApiTestSpark(options => options.EnableDemoIntegrations = false);
        // Call app.Run() in your web application to start the host.
        #endregion
    }

    static async Task HttpPipelineAsync()
    {
        #region http-pipeline
        var network = new FakeHttpResponseHandler();
        network.ForRequest("/api/weather")
            .RespondWith(HttpStatusCode.OK, new WeatherData("Example City", 21));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpClientUtility(options => options.EnableResilience = false);
        services.AddWebSparkOpenTelemetry();
        services.AddWebSparkHttpRequestResultServiceWithOpenTelemetry();
        services.UseFakeHttpResponseHandler(network);
        services.AddHttpClientCrawler();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var http = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();
        var response = await http.HttpSendRequestResultAsync(
            new HttpRequestResult<WeatherData>
            {
                RequestPath = "https://synthetic.example.test/api/weather"
            });

        network.VerifyRequestCount("/api/weather", Times.Once());
        #endregion
        Require(response.IsSuccessStatusCode && response.ResponseResults?.Temperature == 21, "Fake HTTP response");
        Require(scope.ServiceProvider.GetRequiredService<ISiteCrawler>() is not null, "Crawler registration");
    }

    static async Task ThemesAsync()
    {
        #region themes
        var network = new FakeHttpResponseHandler();
        network.ForRequest("/api/5.json").RespondWith(HttpStatusCode.ServiceUnavailable);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddHttpClientUtility(options => options.EnableResilience = false);
        services.UseFakeHttpResponseHandler(network);
        services.AddBootswatchThemeSwitcher();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var styles = await ActivatorUtilities
            .CreateInstance<BootswatchStyleProvider>(scope.ServiceProvider)
            .GetSiteStylesAsync();
        #endregion
        Require(styles.Any(style => style.name == "Yeti"), "Offline Yeti fallback");
    }

    static void BundledThemes()
    {
        #region bundled-themes
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBootswatchBundledThemes(options =>
            options.AddTheme("Acme", "/css/acme.min.css", "Our brand theme"));
        using var provider = services.BuildServiceProvider();
        var themes = provider.GetRequiredService<StyleCache>().GetAllStyles();
        #endregion
        Require(themes.Count == 28 && themes.Exists(theme => theme.name == "Acme"), "Bundled and added themes");
    }

    static void TailwindThemes()
    {
        string? savedChoice = "gazette";
        #region tailwind-themes
        foreach (var theme in TailwindThemeCatalog.All)
            Console.WriteLine($"{theme.Name}: {theme.Url}");

        // Unknown names return null, so text from a cookie never reaches a URL.
        var chosen = TailwindThemeCatalog.Find(savedChoice) ?? TailwindThemeCatalog.All[0];
        #endregion
        Require(chosen.Name == "Gazette", "Tailwind theme choice");
    }

    static void DataSparkPage()
    {
        #region dataspark-page
        var data = CsvLoader.Parse(
            "Region;Product;Sales\nNorth;Tea;120\nNorth;Coffee;80\nSouth;Tea;300",
            new CsvLoadOptions { DetectDelimiter = true });

        var page = data.GetPage(new DataPageRequest
        {
            Search = "tea",
            Sort = [new DataSort("Sales", Descending: true)],
            Take = 10
        });

        // In a web application: app.MapGet("/rows", (HttpRequest request) => ...)
        var query = new Dictionary<string, string?> { ["draw"] = "1", ["start"] = "0", ["length"] = "10" };
        DataTablesPage answer = data.GetDataTablesPage(name => query.GetValueOrDefault(name));
        #endregion
        Require(page is { MatchCount: 2, TotalCount: 3 } && page.Rows[0][2] == "300", "DataSpark page");
        Require(answer is { Draw: 1, RecordsTotal: 3 } && answer.Data.Count == 3, "DataSpark DataTables page");

        #region dataspark-export
        var shares = data.Pivot(new PivotDefinition
        {
            Rows = ["Region"],
            Value = "Sales",
            Aggregate = Aggregate.Sum,
            ShareOf = PivotShare.Total,
            RowSort = PivotSort.HighestTotal
        });
        string csv = shares.ToCsv();
        #endregion
        Require(csv == "Region,\"Sum of Sales, share of total\"\r\nSouth,0.6\r\nNorth,0.4\r\nTotal,1\r\n", "DataSpark export");
    }

    static void DataSpark()
    {
        #region dataspark
        var data = CsvLoader.Parse("""
            Region,Product,Sales
            North,Tea,120
            North,Coffee,80
            South,Tea,0
            South,Coffee,200
            """, new CsvLoadOptions { Name = "sales" });

        foreach (var column in data.Profile().Columns)
            Console.WriteLine($"{column.Name}: {column.Kind}, {column.DistinctCount} different values");

        var table = data.Pivot(new PivotDefinition
        {
            Rows = ["Region"],
            Columns = ["Product"],
            Value = "Sales",
            Aggregate = Aggregate.Sum
        });
        var chart = table.ToChartData();
        #endregion
        Require(table.GrandTotal == 400 && chart.Labels.Count == 2 && chart.Series[1].Name == "Tea" && chart.Series[1].Values[1] == 0, "DataSpark pivot");
    }

    static void DataSparkGroup()
    {
        #region dataspark-group
        var data = CsvLoader.Parse("""
            Ordered,Sales
            2024-01-15,100
            2024-02-03,150
            2025-01-20,130
            2025-02-11,90
            2025-02-28,60
            2025-06-30,75
            """);

        var table = data.Pivot(new PivotDefinition
        {
            Rows = ["Month"],
            Columns = ["Year"],
            Groupings =
            [
                PivotGrouping.ByDate("Ordered", DatePart.MonthOfYear, "Month"),
                PivotGrouping.ByDate("Ordered", DatePart.Year, "Year")
            ],
            Value = "Sales",
            Aggregate = Aggregate.Sum,
            Filters = [DataFilter.DateRange("Ordered", null, new DateOnly(2025, 3, 31))]
        });
        #endregion
        Require(table.ToCsv() == "Month,2024,2025,Total\r\nJanuary,100,130,230\r\nFebruary,150,150,300\r\nTotal,250,280,530\r\n", "DataSpark groups");
    }

    static void DataSparkCompare()
    {
        #region dataspark-compare
        var data = CsvLoader.Parse("""
            Team,Agents,Hours
            North,1,9
            North,2,7
            South,3,4
            South,4,
            South,5,2
            """);

        var trend = data.Compare("Agents", "Hours");
        Console.WriteLine($"Correlation {trend.Correlation?.Coefficient:0.00} from {trend.UsedRowCount} rows");

        foreach (var group in data.Compare("Team", "Hours").Groups!)
            Console.WriteLine($"{group.Value}: {group.Numbers.Mean} hours on average");

        var chart = data["Hours"].ToHistogram().ToChartData();
        #endregion
        Require(trend.Correlation?.Coefficient < -0.9 && trend.ExcludedRowCount == 1 && chart.Series[0].Values.Sum() == 4, "DataSpark comparison");
    }

    static async Task TasksAsync()
    {
        #region tasks
        await using var processor = new TaskListProcessorEnhanced("documentation");
        await processor.InitializeAsync();
        var factories = new Dictionary<string, Func<CancellationToken, Task<object?>>>
        {
            ["first"] = token => Task.FromResult<object?>("first result"),
            ["second"] = token => Task.FromResult<object?>("second result")
        };
        var progress = new InlineProgress<TaskProgress>(value =>
            Console.WriteLine($"{value.CompletedTasks}/{value.TotalTasks} completed"));
        await processor.ProcessTasksAsync(factories, progress, CancellationToken.None);
        var completed = processor.TaskResults;
        #endregion
        Require(completed.Count == 2 && completed.All(result => result.IsSuccessful), "Task factories and progress");
    }

    static async Task TaskDefinitionsAsync()
    {
        #region task-definitions
        await using var processor = new TaskListProcessorEnhanced("definitions");
        await processor.InitializeAsync();
        var definitions = new[]
        {
            new TaskDefinition
            {
                Name = "prepare",
                Priority = 10,
                Factory = token => Task.FromResult<object?>("prepared")
            },
            new TaskDefinition
            {
                Name = "process",
                Priority = 1,
                Timeout = TimeSpan.FromSeconds(5),
                Factory = token => Task.FromResult<object?>("processed")
            }
        };
        await processor.ProcessTaskDefinitionsAsync(definitions);
        #endregion
        Require(processor.TaskResults.Count == 2, "Task definitions");
    }

    static void TaskServices()
    {
        #region task-services
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTaskListProcessor(options => options.MaxConcurrentTasks = 4);
        using var provider = services.BuildServiceProvider();
        var processor = provider.GetRequiredService<TaskListProcessorEnhanced>();
        #endregion
        Require(processor is not null, "Task processor DI");
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Documentation example failed: " + message);
    }
}

#region progress-helper
sealed class InlineProgress<T>(Action<T> handler) : IProgress<T>
{
    public void Report(T value) => handler(value);
}
#endregion

#region weather-model
sealed record WeatherData(string City, double Temperature);
#endregion
