# Bundled themes

This folder builds the themes that ship in `WebSpark.Bootswatch` and `WebSpark.TailwindThemes`. The output is committed, so a normal .NET build does not need Node.js.

```powershell
npm ci --prefix eng/themes
npm run build --prefix eng/themes   # rebuild the themes and their catalog
npm run check --prefix eng/themes   # fail if the committed files are out of date
```

`eng/verify.ps1` runs the check. Do not edit `wwwroot/themes` or `Themes/catalog.json` in either package by hand.

## Add a custom Bootstrap theme

Make a folder in `custom/`. Its name becomes the URL, so use lowercase letters, numbers and hyphens. For a Make Bold theme:

```text
custom/make-bold/
  theme.json         { "name": "Make Bold", "description": "...", "preview": "https://..." }
  _variables.scss    Bootstrap variables, such as $primary and $font-family-sans-serif
  _bootswatch.scss   extra rules, added after Bootstrap; may be empty
  fonts/             optional: .woff2 files and their license
```

These are the same two Sass files that Bootswatch themes use, so an existing theme in `node_modules/bootswatch/dist` is a good starting point. `preview` is optional.

- **Your own fonts:** add `@font-face` rules to `_bootswatch.scss`, with URLs such as `fonts/InterTight.woff2`.
- **Google Fonts:** import the Google URL as usual and add the matching `@fontsource` package. The build replaces the import with bundled files.
- The build stops if a theme would still load a remote file.

Preview a theme without changing the package:

```powershell
node eng/themes/build.mjs --custom <folder of themes> --out <output folder>
```

Then build, update the theme counts in `BundledThemeTests.cs`, `eng/DocsApi/Examples.cs` and the package README, and add a release note.

## Stylesheets for spk- classes

Each theme also gets a `spk.min.css`. The files are in `spk/`:

| File | Purpose |
| --- | --- |
| `contract.json` | Every class and `--spk-` variable. The build copies it into the package and stops if a stylesheet does not match it. |
| `generate.mjs` | Copies a theme's Bootstrap rules to the matching `spk-` classes |
| `structure.css` | Layout, and classes with no Bootstrap match. Use the theme's variables here, not fixed colors. |
| `fixes/<slug>.css` | Optional corrections for one theme, such as contrast |

Other repositories style the same classes, so treat a removed or renamed class as a breaking change.

## Add a Tailwind theme

1. Copy a folder in `tailwind/`. Its name becomes the URL. Change `theme.json` and `theme.css`.
2. Style every class and variable in `spk/contract.json`. The build stops if one is missing or unknown.
3. Repeat the dark colors in `@media (prefers-color-scheme: dark)`, as the other themes do. A test compares the two.
4. For Google Fonts, import the Google URL and add the matching `@fontsource` package. The build replaces the import with bundled files.
5. Build, then update the test, the package README and the release notes. Check contrast in UISampleSpark, in light and dark.

## Update Bootswatch

1. Change the `bootswatch` and `bootstrap` versions in `package.json` together, then run `npm install --prefix eng/themes`.
2. Add new themes to `themes.json`. Use only themes that are in the npm package.
3. Build, then update the version in the package README and guide.
4. Check contrast again for the themes that the package README says have passed.

Sass stays on 1.x: Bootstrap 5.3 does not compile with Sass 2.
