---
layout: layouts/doc.njk
title: "Integrate themes into your layout"
package: bootswatch
tags: [docs]
order: 10
---

Bootswatch targets .NET 10 and can be consumed by .NET 11 hosts. Register `AddHttpClientUtility()` before `AddBootswatchThemeSwitcher()`.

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

## Caching and offline fallback

`StyleCache` retains theme metadata, and `BootswatchStyleProvider` retrieves the catalog. If the theme API is unavailable, Yeti remains available.

This compiled example uses a fake failing theme API and checks the fallback:

<!-- snippet:themes -->

The example imports `WebSpark.Bootswatch`, `WebSpark.Bootswatch.Provider`, the base HTTP and Testing namespaces, and Microsoft DI/configuration.

## Legacy themes

The site-specific `mom` and `texecon` themes resolve to Yeti. Bootstrap and Bootswatch keep their original attribution and MIT notices.

See [all theme APIs](/api/bootswatch/) for providers, helpers, options, tag helpers and middleware.
