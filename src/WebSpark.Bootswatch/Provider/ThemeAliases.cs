using System.Collections.Frozen;

namespace WebSpark.Bootswatch.Provider;

/// <summary>
/// Maps theme names that are no longer shipped to the theme that replaces them, so a site that
/// still requests a removed theme gets a working theme instead of unstyled Bootstrap.
/// </summary>
internal static class ThemeAliases
{
    /// <summary>The always-available theme that removed themes resolve to.</summary>
    internal const string FallbackThemeName = "Yeti";

    private static readonly FrozenDictionary<string, string> Aliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Site-specific themes removed in 2.6.0.
            ["mom"] = FallbackThemeName,
            ["texecon"] = FallbackThemeName,
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Returns the replacement theme name for a removed theme, or the name unchanged.
    /// </summary>
    internal static string Resolve(string name) =>
        Aliases.TryGetValue(name, out var replacement) ? replacement : name;
}
