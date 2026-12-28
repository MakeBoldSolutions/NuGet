using System.Reflection;
using System.Text.Json;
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
        Assert.HasCount(27, styles);
        CollectionAssert.AreEqual(names.Order(StringComparer.OrdinalIgnoreCase).ToArray(), names);
        CollectionAssert.AllItemsAreUnique(names);
        CollectionAssert.IsSubsetOf(new[] { "Darkly", "Make Bold", "Yeti" }, names);
        foreach (var style in styles)
        {
            Assert.StartsWith(UrlPrefix, style.cssCdn!);
            Assert.IsNotNull(style.description, style.name);
        }
    }

    [TestMethod]
    public void BundledThemes_EveryStylesheetAndFontExistsAndNothingIsRemote()
    {
        foreach (var (name, url) in CreateCache().GetAllStyles().SelectMany(style => new[] { (style.name, style.cssCdn!), (style.name, style.spkCss!) }))
        {
            var file = Path.Combine(ThemesFolder(), url[UrlPrefix.Length..].Split('?')[0]);
            Assert.IsTrue(File.Exists(file), file);
            var css = File.ReadAllText(file);

            foreach (var remote in new[] { "@import", "sourceMappingURL", "fonts.googleapis.com" })
            {
                Assert.IsFalse(css.Contains(remote, StringComparison.Ordinal), $"{name} contains {remote}");
            }
            foreach (Match match in Regex.Matches(css, @"url\([""']?(?!data:)([^)""']+)"))
            {
                var target = match.Groups[1].Value;
                if (target.StartsWith('#')) continue;
                Assert.IsTrue(File.Exists(Path.Combine(Path.GetDirectoryName(file)!, target)), $"{name} uses {target}");
            }
        }
    }

    [TestMethod]
    public void SpkStylesheets_DefineEveryContractTokenAndOnlyContractClasses()
    {
        using var contract = JsonDocument.Parse(File.ReadAllText(Path.Combine(ThemesFolder(), "spk-contract.json")));
        var tokens = contract.RootElement.GetProperty("tokens").EnumerateArray().Select(token => $"--spk-{token.GetString()}:").ToArray();
        var classes = contract.RootElement.GetProperty("classes").EnumerateObject()
            .SelectMany(group => group.Value.EnumerateArray()).Select(item => item.GetString()!).Order(StringComparer.Ordinal).ToArray();

        foreach (var style in CreateCache().GetAllStyles())
        {
            var css = File.ReadAllText(Path.Combine(ThemesFolder(), style.spkCss![UrlPrefix.Length..].Split('?')[0]));
            foreach (var token in tokens) Assert.Contains(token, css, style.name);

            // Quoted and url() text can hold dots that are not class names.
            var selectors = Regex.Replace(css, @"url\([^)]*\)|""[^""]*""|/\*.*?\*/", "", RegexOptions.Singleline);
            var used = Regex.Matches(selectors, @"\.([a-zA-Z][\w-]*)").Select(match => match.Groups[1].Value)
                .Distinct().Order(StringComparer.Ordinal).ToArray();
            CollectionAssert.AreEqual(classes, used, style.name);
        }
    }

    [TestMethod]
    public void SpkStylesheets_FollowTheSystemWhenThePageSetsNoMode()
    {
        const string system = ":where(:root):not([data-bs-theme])";
        foreach (var style in CreateCache().GetAllStyles())
        {
            var css = File.ReadAllText(Path.Combine(ThemesFolder(), style.spkCss![UrlPrefix.Length..].Split('?')[0]));

            // Every rule that starts with the dark attribute has a copy for the system setting.
            var dark = Regex.Matches(css, @"(?<=[{},])\[data-bs-theme=""?dark""?\]([^,{]*)").Select(match => match.Groups[1].Value).ToArray();
            var copies = Regex.Matches(css, $@"(?<=[{{,]){Regex.Escape(system)}([^,{{]*)").Select(match => match.Groups[1].Value).ToArray();
            Assert.IsNotEmpty(dark, style.name);
            CollectionAssert.AreEqual(dark, copies, style.name);
            Assert.Contains("@media(prefers-color-scheme: dark)", css, style.name);
            Assert.Contains("@media(prefers-reduced-motion: reduce){*,::before,::after,::backdrop", css, style.name);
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
        var cache = CreateCache(options => options.AddTheme("Acme Brand", "/css/acme.css", "Brand"));

        Assert.HasCount(28, cache.GetAllStyles());
        Assert.AreEqual("/css/acme.css", BootswatchThemeHelper.GetThemeUrl(cache, "acme brand"));
        Assert.IsNull(cache.GetStyle("Acme Brand").spkCss);
        Assert.Contains(
            "data-theme=\"Acme Brand\" data-theme-url=\"/css/acme.css\"",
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

        Assert.HasCount(27, cache.GetAllStyles());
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
