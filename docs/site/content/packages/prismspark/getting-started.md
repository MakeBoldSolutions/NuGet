---
layout: layouts/doc.njk
title: PrismSpark syntax highlighting
package: prismspark
section: guide
tags: [docs]
---

PrismSpark converts source text into tokens and highlighted HTML. Install `WebSpark.PrismSpark`
from the coordinated suite, then initialize built-in grammars and plugins once at application startup.

```csharp
using WebSpark.PrismSpark;
using WebSpark.PrismSpark.Highlighting;

PrismSpark.Initialize();
var highlighter = new HtmlHighlighter();
var html = highlighter.Highlight("var answer = 42;", LanguageGrammars.CSharp, "csharp");
```

The output contains encoded code and token spans. Place it in a `pre`/`code` block with a matching
stylesheet. Source text is highlighted rather than executed. Use trusted grammar registrations and
renderer/plugin implementations; do not accept arbitrary grammars from public requests.

Grammar patterns use a five-second match timeout when no explicit timeout is provided. Bound public
input sizes and handle `RegexMatchTimeoutException` in hosts that accept untrusted source text.

`EnhancedHtmlHighlighter` adds line numbers and highlighting options. `ThemedHtmlHighlighter` and
`ThemeManager` provide built-in themes and CSS. The library also supports custom grammars and hooks.

- [Package overview](/packages/prismspark/)
- [Complete API reference](/api/prismspark/)
- [Interactive gallery, editor, Markdown and Pug demos](https://demo.makeboldspark.com/prism/)

The package targets .NET 10 and .NET 11. The package ID and namespaces from the original repository
are preserved. Source provenance and the pinned upstream grammar test corpus are recorded in
`migration-sources.json`; original notices remain under `LICENSES`.
