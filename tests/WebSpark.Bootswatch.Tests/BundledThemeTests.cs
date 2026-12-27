using System.Reflection;
using System.Text.RegularExpressions;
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

        var names = styles.Select(style => style.name).ToArray();
        Assert.HasCount(26, styles);
        CollectionAssert.AreEqual(names.Order(StringComparer.OrdinalIgnoreCase).ToArray(), names);
        CollectionAssert.AllItemsAreUnique(names);
        CollectionAssert.IsSubsetOf(new[] { "Darkly", "Yeti" }, names);
        foreach (var style in styles)
        {
            Assert.StartsWith(UrlPrefix, style.cssCdn!);
            Assert.IsNotNull(style.description, style.name);
        }
    }

    [TestMethod]
    public void BundledThemes_EveryStylesheetAndFontExistsAndNothingIsRemote()
    {
        foreach (var style in CreateCache().GetAllStyles())
        {
            var file = Path.Combine(ThemesFolder(), style.cssCdn![UrlPrefix.Length..].Split('?')[0]);
            Assert.IsTrue(File.Exists(file), file);
            var css = File.ReadAllText(file);

            foreach (var remote in new[] { "@import", "sourceMappingURL", "fonts.googleapis.com" })
            {
                Assert.IsFalse(css.Contains(remote, StringComparison.Ordinal), $"{style.name} contains {remote}");
            }
            foreach (Match match in Regex.Matches(css, @"url\([""']?(?!data:)([^)""']+)"))
            {
                var target = match.Groups[1].Value;
                if (target.StartsWith('#')) continue;
                Assert.IsTrue(File.Exists(Path.Combine(Path.GetDirectoryName(file)!, target)), $"{style.name} uses {target}");
            }
        }
    }

    [TestMethod]
    public void BundledThemes_AreNotEmbeddedInTheAssembly()
    {
        var resources = typeof(StyleCache).Assembly.GetManifestResourceNames();

        CollectionAssert.Contains(resources, "WebSpark.Bootswatch.Themes.catalog.json");
        Assert.IsFalse(resources.Any(name => name.EndsWith(".css") || name.EndsWith(".woff2")));
    }

    [TestMethod]
    public void AddTheme_NewName_AppearsInSwitcherAndResolves()
    {
        var cache = CreateCache(options => options.AddTheme("Make Bold", "/css/make-bold.css", "Brand"));

        Assert.HasCount(27, cache.GetAllStyles());
        Assert.AreEqual("/css/make-bold.css", BootswatchThemeHelper.GetThemeUrl(cache, "make bold"));
        Assert.Contains(
            "data-theme=\"Make Bold\" data-theme-url=\"/css/make-bold.css\"",
            BootswatchThemeHelper.GetThemeSwitcherHtml(cache, new DefaultHttpContext()));
    }

    [TestMethod]
    public void ThemeCookie_NameWithASpace_IsReadBack()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "bootswatch-theme=Make%20Bold"; // As the switcher script writes it

        Assert.AreEqual("Make Bold", BootswatchThemeHelper.GetCurrentThemeName(context));
    }

    [TestMethod]
    public void AddTheme_BundledName_ReplacesTheBundledTheme()
    {
        var cache = CreateCache(options => options.AddTheme("yeti", "/css/yeti.css"));

        Assert.HasCount(26, cache.GetAllStyles());
        Assert.AreEqual("/css/yeti.css", cache.GetStyle("Yeti").cssCdn);
    }

    [TestMethod]
    public void AddTheme_RepeatedOrBlankName_Throws()
    {
        var options = new BundledThemeOptions().AddTheme("Acme", "/a.css");

        Assert.Throws<ArgumentException>(() => options.AddTheme("ACME", "/b.css"));
        Assert.Throws<ArgumentException>(() => options.AddTheme(" ", "/b.css"));
    }

    [TestMethod]
    public async Task RemovedThemeName_ResolvesToYetiUnlessTheSiteAddsIt()
    {
        Assert.AreEqual("Yeti", CreateCache().GetStyle("mom").name);

        using var provider = CreateServices(options => options.AddTheme("mom", "/css/mom.css"));
        Assert.AreEqual("/css/mom.css", provider.GetRequiredService<StyleCache>().GetStyle("mom").cssCdn);
        Assert.AreEqual("/css/mom.css", (await provider.GetRequiredService<IStyleProvider>().GetAsync("MOM")).cssCdn);
        Assert.AreEqual("Yeti", (await provider.GetRequiredService<IStyleProvider>().GetAsync("texecon")).name);
        Assert.IsNull((await provider.GetRequiredService<IStyleProvider>().GetAsync("not-a-theme")).name);
    }

    [TestMethod]
    public void ThemesPath_UnderASubPath_ChangesBundledUrls()
    {
        var cache = CreateCache(options => options.ThemesPath = "/app/_content/WebSpark.Bootswatch/themes/");

        Assert.StartsWith("/app/_content/WebSpark.Bootswatch/themes/yeti/bootstrap.min.css?v=", cache.GetStyle("Yeti").cssCdn!);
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
