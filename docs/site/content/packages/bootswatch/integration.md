---
layout: layouts/doc.njk
title: "Integrate themes into your layout"
package: bootswatch
tags: [docs]
order: 10
---

Bootswatch targets .NET 10 and can be consumed by .NET 11 hosts. Choose how your site gets its themes:

| Registration | Where themes come from | Also needs |
| --- | --- | --- |
| `AddBootswatchBundledThemes()` | Your own site, including fonts | Nothing |
| `AddBootswatchThemeSwitcher()` | The Bootswatch CDN | `AddHttpClientUtility()` first, then `app.UseBootswatchAll()` |

## Bundled themes

The package includes 26 Bootswatch 5.3.8 themes. This compiled example registers them and adds one of your own:

<!-- snippet:bundled-themes -->

`AddTheme` accepts any complete Bootstrap stylesheet. A theme with the same name as a bundled theme replaces it. If the site runs under a sub-path, set `options.ThemesPath` to include it.

Each bundled theme also has a stylesheet for `spk-` class names, which do not depend on Bootstrap. Its URL is `StyleModel.spkCss`. See the [package README](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.Bootswatch/README.md#one-set-of-html-for-every-theme).

The bundled fonts cover Latin and extended Latin characters. Other scripts use the visitor's own fonts.

## Layout setup

Add this to `_ViewImports.cshtml`:

```cshtml
@addTagHelper *, WebSpark.Bootswatch
```

Place the switcher and its script in your layout:

```html
<bootswatch-theme-switcher />
<script src="/_content/WebSpark.Bootswatch/js/bootswatch-theme-switcher.js"></script>
```

Your stylesheet link also needs to select the current theme. The [complete sample layout](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.Bootswatch/Samples/BootswatchLayout.cshtml) shows theme cookies, the stylesheet URL and light/dark mode together.

## CDN caching and offline fallback

`StyleCache` retains theme metadata, and `BootswatchStyleProvider` retrieves the catalog. If the theme API is unavailable, Yeti remains available.

This compiled example uses a fake failing theme API and checks the fallback:

<!-- snippet:themes -->

The example imports `WebSpark.Bootswatch`, `WebSpark.Bootswatch.Provider`, the base HTTP and Testing namespaces, and Microsoft DI/configuration.

## Legacy themes

The site-specific `mom` and `texecon` themes resolve to Yeti, unless you add your own theme with that name to the bundled themes. Bootstrap and Bootswatch keep their original attribution and MIT notices.

See [all theme APIs](/api/bootswatch/) for providers, helpers, options, tag helpers and middleware.
