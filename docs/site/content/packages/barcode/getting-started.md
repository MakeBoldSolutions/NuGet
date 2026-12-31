---
layout: layouts/doc.njk
title: Generate barcodes and QR codes
package: barcode
tags: [docs]
---

`WebSpark.Barcode` generates Code 128, Code 39, Code 93, EAN-13, EAN-8, UPC-A, ITF, Codabar, QR Code, Data Matrix, PDF417 and Aztec. It targets .NET 10 and .NET 11. Create a `BarcodeGenerator` directly or register it as a singleton. There is no web framework or native graphics dependency.

## Generate an image

<!-- snippet:barcode -->

Return `image/svg+xml` or `image/png` from your application's endpoint. `ToSvg(title)` safely escapes an optional accessible title. Printed labels belong outside the symbol. Store the returned PNG bytes or SVG text when needed; the package does not write files or store payloads.

## Input rules

| Format | Accepted data |
|---|---|
| Code 128 / Code 93 | Printable ASCII, at most 80 characters |
| Code 39 | Uppercase A–Z, digits, spaces and `-.$/+%`; do not add `*` guards |
| EAN-13 | 12 data digits or 13 digits with a valid check digit |
| EAN-8 | 7 data digits or 8 digits with a valid check digit |
| UPC-A | 11 data digits or 12 digits with a valid check digit |
| ITF | An even number of ASCII digits, at most 80; no automatic check digit |
| Codabar | A–D start/end guards, enclosing digits or `-$:/.+` |
| Matrix formats | UTF-8 text, at most 2,048 UTF-16 characters; format capacities may be smaller |

Retail formats calculate a missing check digit and reject an incorrect one. Read `BarcodeResult.Value` to obtain the actual encoded value. The package preserves spaces, case and leading zeros. Invalid inputs throw `ArgumentException`.

## Rendering and scanning

Use `ModuleSize` (1–8 pixels) instead of an arbitrary image width. Every module uses an integer number of pixels, with the same geometry in SVG and PNG. `BarHeight` controls linear bars. Quiet zones cannot be reduced below the package minimum for the format. Color values use `#RRGGBB`, with dark bars on a light background and at least 4.5:1 contrast. Output is limited to four million pixels.

Avoid stretching images or cropping quiet zones. Use the actual size returned in `Width` and `Height`. QR error correction is configurable through `ErrorCorrection`. Test printed labels with your scanner; rendering defaults are not GS1 certification, and generic Code 128 does not apply GS1 Application Identifiers or FNC1 automatically.

## Migrating from BarcodeLib

The API is redesigned around immutable options and results. Replace mutable `BarcodeLib.Barcode.Encode(TYPE, data)` calls with `generator.Generate(data, options)`. Replace `GetSvg()` / `GetImageData()` with `ToSvg()` / `ToPng()`.

This release replaces the useful generation workflows from [MakeBoldSolutions/barcodelib](https://github.com/MakeBoldSolutions/barcodelib); it does not preserve every legacy symbology, JSON/XML save file, label, rotation or native image format. Consumers of the old BarcodeLib NuGet package must migrate explicitly. Existing BarcodeLib releases remain separate from this package.

The new [playground](https://demo.makeboldspark.com/barcode), [format gallery](https://demo.makeboldspark.com/barcode/samples) and [product QR example](https://demo.makeboldspark.com/barcode/product) live in DemoSite. The old barcode address redirects there.

## Read more

[From Lines to Links](https://demo.makeboldspark.com/barcode/history) tells the history of the barcode, from the first UPC scan to QR codes and GS1 Digital Link. It also explains what changed when this package replaced BarcodeLib.

[Complete API reference](/api/barcode/) · [Package overview](/packages/barcode/)
