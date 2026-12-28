---
layout: layouts/doc.njk
title: "Link a Tailwind theme"
package: tailwind-themes
tags: [docs]
order: 10
---

`WebSpark.TailwindThemes` serves finished Tailwind CSS themes from your own site. Your project needs no Node.js and no Tailwind build. It targets .NET 10 and also works in .NET 11 hosts.

## Link one stylesheet

```html
<link rel="stylesheet" href="/_content/WebSpark.TailwindThemes/themes/blueprint/spk.min.css" />
<button type="button" class="spk-btn spk-btn--primary">Save</button>
```

Your app must serve static files. Nothing needs to be registered. Each stylesheet is complete, so link one theme at a time.

## Let visitors choose

This compiled example lists the themes and checks a saved choice:

<!-- snippet:tailwind-themes -->

`Url` starts at the root of the site. If your site runs under a sub-path, use `Url.Content("~" + theme.Url)`.

## Class names

Themes style `spk-` class names. The list is in the package at `themes/spk-contract.json`, and it is the same list that [WebSpark.Bootswatch](/packages/bootswatch/) uses. Visitors can therefore switch between Bootstrap and Tailwind themes without any change to your HTML.

Tailwind's utility classes, such as `flex` or `p-4`, are not included.

## Light and dark

Set `data-bs-theme="light"` or `"dark"` on `<html>`. Without it, pages follow the visitor's system setting.

- [Package overview](/packages/tailwind-themes/)
- [Complete API reference](/api/tailwind-themes/)
- [UISampleSpark](https://github.com/MakeBoldSolutions/UISampleSpark), a complete sample app
