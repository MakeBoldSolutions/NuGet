---
layout: layouts/doc.njk
title: "Slurper: extract and serialize data"
package: slurper
order: 1
tags: [docs]
---

Install `WebSpark.Slurper` for .NET 10 or .NET 11. Register `services.AddSlurper()` from `WebSpark.Slurper.Extensions`, then inject `ISlurperFactory` or an extractor from `WebSpark.Slurper.Extractors`.

<!-- snippet:slurper -->

JSON keys lose punctuation: `product_catalog` becomes `productcatalog`. Named arrays are wrapped under `<name>List`; for a products array use `root.productcatalog.products.productsList`. XML repeated child elements also become lists. CSV headers become properties. HTML extraction expects XML-compatible structured markup.

Use `ExtractFromFile` or `ExtractFromFileAsync` with a path your application controls. The public demo uses bundled product catalogs and makes no remote extraction requests. Avoid accepting arbitrary paths or remote URLs from visitors.

The static `XmlSlurper` and `JsonSlurper` APIs, serializers, YAML plugin and dynamic objects remain in the same namespaces. Existing .NET 8/.NET 9 consumers can keep standalone version 3.5.2; the coordinated suite supports .NET 10/.NET 11.

[Try the demos](https://demo.makeboldspark.com/slurper/) or browse the [complete API reference](/api/slurper/).
