using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace WebSpark.HttpClientUtility.Crawler;

/// <summary>One link in a page. <see cref="Target"/> is null when the address is not valid.</summary>
internal sealed record HtmlLink(string Text, Uri? Target, bool IsPage);

/// <summary>Reads the links and anchors of a page the way a browser does.</summary>
internal static partial class HtmlLinkReader
{
    // "#recent" in a script, also as part of a selector such as a[href="#recent"].
    [GeneratedRegex("""["'`]#([^"'`\s]+)["'`]""")]
    private static partial Regex ScriptAnchor();

    // Relations that name a server or a service, not a file to load.
    private static readonly string[] NotAFile = ["preconnect", "dns-prefetch", "pingback", "edituri", "profile"];

    /// <summary>Links and files of the page, with absolute addresses.</summary>
    /// <param name="document">The page.</param>
    /// <param name="pageUrl">The address the page was really read from, after redirects.</param>
    public static IEnumerable<HtmlLink> ReadLinks(HtmlDocument document, Uri pageUrl)
    {
        var baseUrl = pageUrl;
        var baseHref = document.DocumentNode.Descendants("base")
            .Select(node => Value(node, "href")).FirstOrDefault(href => href.Length > 0);
        if (baseHref is not null && Uri.TryCreate(pageUrl, baseHref, out var declared))
        {
            baseUrl = declared;
        }

        foreach (var node in document.DocumentNode.Descendants())
        {
            if (node.NodeType != HtmlNodeType.Element || node.Ancestors("template").Any())
            {
                continue;
            }

            foreach (var (address, isPage) in Addresses(node))
            {
                if (address.Length == 0)
                {
                    continue;
                }

                if (!Uri.TryCreate(baseUrl, address, out var target))
                {
                    yield return new HtmlLink(address, null, isPage);
                }
                else if (target.Scheme == Uri.UriSchemeHttp || target.Scheme == Uri.UriSchemeHttps)
                {
                    yield return new HtmlLink(address, target, isPage);
                }
            }
        }
    }

    /// <summary>The names that a <c>#name</c> link can point to, including those that a script on the page handles itself, such as tabs and filters.</summary>
    public static HashSet<string> ReadAnchors(HtmlDocument document)
    {
        var anchors = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in document.DocumentNode.Descendants().Where(node => node.NodeType == HtmlNodeType.Element))
        {
            anchors.Add(Value(node, "id"));
            if (node.Name == "a")
            {
                anchors.Add(Value(node, "name"));
            }
            else if (node.Name == "script")
            {
                anchors.UnionWith(ScriptAnchor().Matches(node.InnerText).Select(match => match.Groups[1].Value));
            }
        }

        anchors.Remove(string.Empty);
        return anchors;
    }

    private static IEnumerable<(string Address, bool IsPage)> Addresses(HtmlNode node)
    {
        switch (node.Name)
        {
            case "a" or "area":
                yield return (Value(node, "href"), true);
                break;
            case "iframe":
                yield return (Value(node, "src"), true);
                break;
            case "link":
                var relation = Value(node, "rel").Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (!relation.Any(name => NotAFile.Contains(name, StringComparer.OrdinalIgnoreCase)))
                {
                    yield return (Value(node, "href"), false);
                }

                break;
            case "meta":
                var name = Value(node, "property") + Value(node, "name");
                if (name is "og:image" or "twitter:image")
                {
                    yield return (Value(node, "content"), false);
                }

                break;
            case "img" or "script" or "source" or "video" or "audio" or "track" or "embed":
                yield return (Value(node, "src"), false);
                foreach (var image in SourceSet(Value(node, "srcset")))
                {
                    yield return (image, false);
                }

                break;
        }
    }

    // "small.jpg 480w, large.jpg 2x". An address can contain a comma, but not a space.
    private static IEnumerable<string> SourceSet(string value) =>
        value.Split(", ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(candidate => candidate.Split((char[]?)null, 2)[0].TrimEnd(','));

    private static string Value(HtmlNode node, string attribute) =>
        HtmlEntity.DeEntitize(node.GetAttributeValue(attribute, string.Empty))?.Trim() ?? string.Empty;
}
