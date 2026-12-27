using System.Reflection;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WebSpark.Bootswatch.Helpers;
using WebSpark.Bootswatch.Model;
using WebSpark.Bootswatch.Services;

namespace WebSpark.Bootswatch.Tests;

/// <summary>
/// Tests for the themes that ship inside the package. No HTTP services are registered, so any attempt
/// to use the network fails.
/// </summary>
[TestClass]
public class BundledThemeTests
{
    private const string UrlPrefix = "/_content/WebSpark.Bootswatch/themes/";

    [TestMethod]
    public void AddBootswatchBundledThemes_WithoutHttpServicesOrMiddleware_ListsEveryThemeInOrder()
    {
        var styles = CreateCache().GetAllStyles();

        styles.Should().HaveCount(26);
        styles.Select(style => style.name).Should().BeInAscendingOrder(StringComparer.OrdinalIgnoreCase)
            .And.OnlyHaveUniqueItems().And.Contain(["Darkly", "Yeti"]);
        styles.Should().OnlyContain(style => style.cssCdn!.StartsWith(UrlPrefix) && style.description != null);
    }

    [TestMethod]
    public void BundledThemes_EveryStylesheetAndFontExistsAndNothingIsRemote()
    {
        foreach (var style in CreateCache().GetAllStyles())
        {
            var file = Path.Combine(ThemesFolder(), style.cssCdn![UrlPrefix.Length..].Split('?')[0]);
            File.Exists(file).Should().BeTrue(file);
            var css = File.ReadAllText(file);

            css.Should().NotContain("@import").And.NotContain("sourceMappingURL").And.NotContain("fonts.googleapis.com");
            foreach (Match match in Regex.Matches(css, @"url\([""']?(?!data:)([^)""']+)"))
            {
                var target = match.Groups[1].Value;
                if (target.StartsWith('#')) continue;
                File.Exists(Path.Combine(Path.GetDirectoryName(file)!, target)).Should().BeTrue($"{style.name} uses {target}");
            }
        }
    }

    [TestMethod]
    public void BundledThemes_AreNotEmbeddedInTheAssembly()
    {
        var resources = typeof(StyleCache).Assembly.GetManifestResourceNames();

        resources.Should().Contain("WebSpark.Bootswatch.Themes.catalog.json");
        resources.Should().NotContain(name => name.EndsWith(".css") || name.EndsWith(".woff2"));
    }

    [TestMethod]
    public void AddTheme_NewName_AppearsInSwitcherAndResolves()
    {
        var cache = CreateCache(options => options.AddTheme("Make Bold", "/css/make-bold.css", "Brand"));

        cache.GetAllStyles().Should().HaveCount(27);
        BootswatchThemeHelper.GetThemeUrl(cache, "make bold").Should().Be("/css/make-bold.css");
        BootswatchThemeHelper.GetThemeSwitcherHtml(cache, new DefaultHttpContext())
            .Should().Contain("data-theme=\"Make Bold\" data-theme-url=\"/css/make-bold.css\"");
    }

    [TestMethod]
    public void ThemeCookie_NameWithASpace_IsReadBack()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "bootswatch-theme=Make%20Bold"; // As the switcher script writes it

        BootswatchThemeHelper.GetCurrentThemeName(context).Should().Be("Make Bold");
    }

    [TestMethod]
    public void AddTheme_BundledName_ReplacesTheBundledTheme()
    {
        var cache = CreateCache(options => options.AddTheme("yeti", "/css/yeti.css"));

        cache.GetAllStyles().Should().HaveCount(26);
        cache.GetStyle("Yeti").cssCdn.Should().Be("/css/yeti.css");
    }

    [TestMethod]
    public void AddTheme_RepeatedOrBlankName_Throws()
    {
        var options = new BundledThemeOptions().AddTheme("Acme", "/a.css");

        options.Invoking(o => o.AddTheme("ACME", "/b.css")).Should().Throw<ArgumentException>();
        options.Invoking(o => o.AddTheme(" ", "/b.css")).Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public async Task RemovedThemeName_ResolvesToYetiUnlessTheSiteAddsIt()
    {
        CreateCache().GetStyle("mom").name.Should().Be("Yeti");

        using var provider = CreateServices(options => options.AddTheme("mom", "/css/mom.css"));
        provider.GetRequiredService<StyleCache>().GetStyle("mom").cssCdn.Should().Be("/css/mom.css");
        (await provider.GetRequiredService<IStyleProvider>().GetAsync("MOM")).cssCdn.Should().Be("/css/mom.css");
        (await provider.GetRequiredService<IStyleProvider>().GetAsync("texecon")).name.Should().Be("Yeti");
        (await provider.GetRequiredService<IStyleProvider>().GetAsync("not-a-theme")).name.Should().BeNull();
    }

    [TestMethod]
    public void ThemesPath_UnderASubPath_ChangesBundledUrls()
    {
        var cache = CreateCache(options => options.ThemesPath = "/app/_content/WebSpark.Bootswatch/themes/");

        cache.GetStyle("Yeti").cssCdn.Should().StartWith("/app/_content/WebSpark.Bootswatch/themes/yeti/bootstrap.min.css?v=");
    }

    private static StyleCache CreateCache(Action<BundledThemeOptions>? configure = null) =>
        CreateServices(configure).GetRequiredService<StyleCache>();

    private static ServiceProvider CreateServices(Action<BundledThemeOptions>? configure = null) =>
        new ServiceCollection().AddLogging().AddBootswatchBundledThemes(configure).BuildServiceProvider();

    private static string ThemesFolder()
    {
        var folder = new DirectoryInfo(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!);
        while (!File.Exists(Path.Combine(folder.FullName, "MakeBoldSolutions.NuGet.slnx"))) folder = folder.Parent!;
        return Path.Combine(folder.FullName, "src/WebSpark.Bootswatch/wwwroot/themes");
    }
}
