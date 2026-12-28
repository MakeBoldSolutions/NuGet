using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.TailwindThemes.Tests;

[TestClass]
public class TailwindThemeCatalogTests
{
    [TestMethod]
    public void All_ListsEveryThemeInOrder()
    {
        CollectionAssert.AreEqual(new[] { "blueprint", "gazette", "make-bold-cards" }, TailwindThemeCatalog.All.Select(theme => theme.Slug).ToArray());
        var version = typeof(TailwindThemeCatalog).Assembly.GetName().Version!.ToString(3);
        foreach (var theme in TailwindThemeCatalog.All)
        {
            Assert.AreEqual($"/_content/WebSpark.TailwindThemes/themes/{theme.Slug}/spk.min.css?v={version}", theme.Url);
            Assert.IsNotEmpty(theme.Description, theme.Slug);
        }
    }

    [TestMethod]
    [DataRow("gazette", "gazette")]
    [DataRow("GAZETTE", "gazette")]
    [DataRow("Make Bold Cards", "make-bold-cards")]
    [DataRow("../gazette", null)]
    [DataRow("", null)]
    [DataRow(null, null)]
    public void Find_AcceptsSlugsAndNamesOnly(string? value, string? expected) =>
        Assert.AreEqual(expected, TailwindThemeCatalog.Find(value)?.Slug);

    [TestMethod]
    public void Stylesheets_DefineEveryContractTokenAndOnlyContractClasses()
    {
        using var contract = JsonDocument.Parse(File.ReadAllText(PathOf(TailwindThemeCatalog.ContractUrl)));
        var tokens = contract.RootElement.GetProperty("tokens").EnumerateArray().Select(token => $"--spk-{token.GetString()}:").ToArray();
        var classes = contract.RootElement.GetProperty("classes").EnumerateObject()
            .SelectMany(group => group.Value.EnumerateArray()).Select(item => item.GetString()!).Order(StringComparer.Ordinal).ToArray();

        foreach (var theme in TailwindThemeCatalog.All)
        {
            var css = File.ReadAllText(PathOf(theme.Url));
            foreach (var token in tokens) Assert.Contains(token, css, theme.Slug);

            // Quoted and url() text can hold dots that are not class names.
            var selectors = Regex.Replace(css, @"url\([^)]*\)|""[^""]*""|/\*.*?\*/", "", RegexOptions.Singleline);
            var used = Regex.Matches(selectors, @"\.([a-zA-Z][\w-]*)").Select(match => match.Groups[1].Value)
                .Distinct().Order(StringComparer.Ordinal).ToArray();
            CollectionAssert.AreEqual(classes, used, theme.Slug);
        }
    }

    [TestMethod]
    public void Contract_IsTheSameInBothThemePackages() => Assert.AreEqual(
        File.ReadAllText(PathOf("/_content/WebSpark.Bootswatch/themes/spk-contract.json")),
        File.ReadAllText(PathOf(TailwindThemeCatalog.ContractUrl)));

    [TestMethod]
    public void Stylesheets_UseOnlyFilesInThePackage()
    {
        foreach (var theme in TailwindThemeCatalog.All)
        {
            var file = PathOf(theme.Url);
            var css = File.ReadAllText(file);
            Assert.DoesNotContain("@import", css, theme.Slug);
            foreach (Match match in Regex.Matches(css, @"url\([""']?([^)""']+)"))
            {
                Assert.IsTrue(File.Exists(Path.Combine(Path.GetDirectoryName(file)!, match.Groups[1].Value)), $"{theme.Slug} uses {match.Groups[1].Value}");
            }
        }

        Assert.Contains("../fonts/inter-tight/", File.ReadAllText(PathOf(TailwindThemeCatalog.Find("make-bold-cards")!.Url)));
    }

    [TestMethod]
    public void Stylesheets_FollowTheSystemWhenThePageSetsNoMode()
    {
        foreach (var theme in TailwindThemeCatalog.All)
        {
            var css = File.ReadAllText(PathOf(theme.Url));
            var chosen = Regex.Matches(css, @"\[data-bs-theme=""?dark""?\]\{([^}]*)\}");
            var system = Regex.Matches(css, @"@media \(prefers-color-scheme:\s*dark\)\{:root:not\(\[data-bs-theme\]\)\{([^}]*)\}\}");
            Assert.HasCount(1, chosen, theme.Slug);
            Assert.HasCount(1, system, theme.Slug);
            Assert.AreEqual(chosen[0].Groups[1].Value, system[0].Groups[1].Value, theme.Slug);
            Assert.Contains("prefers-reduced-motion", css, theme.Slug);
        }
    }

    private static string PathOf(string url)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "MakeBoldSolutions.NuGet.slnx"))) folder = folder.Parent;
        Assert.IsNotNull(folder, "Run the tests inside the repository.");
        var parts = url.Split('?')[0].Split('/', 4, StringSplitOptions.RemoveEmptyEntries);
        return Path.Combine([folder.FullName, "src", parts[1], "wwwroot", .. parts[2..]]);
    }
}
