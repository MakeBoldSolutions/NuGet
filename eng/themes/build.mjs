// Builds the themes bundled in WebSpark.Bootswatch: every Bootswatch theme in themes.json, plus
// every custom theme in custom/. Each theme also gets a stylesheet for the spk- classes. See README.md.
//
//   node build.mjs                   write src/WebSpark.Bootswatch/wwwroot/themes and Themes/catalog.json
//   node build.mjs --check           fail if the committed files differ from a fresh build
//   node build.mjs --custom <dir> --out <dir>   build elsewhere, to preview a theme
import { cpSync, existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { parseArgs } from 'node:util';
import * as sass from 'sass';
import { compare, generate } from './spk/generate.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const modules = join(here, 'node_modules');
const packageRoot = resolve(here, '../../src/WebSpark.Bootswatch');
const require = createRequire(import.meta.url);
const { values: args } = parseArgs({
  options: { check: { type: 'boolean' }, custom: { type: 'string' }, out: { type: 'string' } },
});

// Google serves more alphabets than these. Other scripts use the visitor's own fonts.
const SUBSETS = ['latin', 'latin-ext'];
const RESERVED = ['fonts', 'licenses'];
const CONTRACT = 'spk-contract.json';
const text = path => readFileSync(path, 'utf8').replace(/\r\n/g, '\n');

function write(path, content) {
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, content);
}

/** Reads a Google Fonts stylesheet URL into families with their weights and styles. */
function parseGoogleFonts(url) {
  const variant = value => {
    const [italic, weight] = value.includes(',') ? value.split(',') : ['0', value];
    return { weight, style: italic === '1' ? 'italic' : 'normal' };
  };
  const { pathname, searchParams } = new URL(url);
  const families = pathname === '/css' ? searchParams.get('family').split('|') : searchParams.getAll('family');
  return families.map(spec => {
    const [family, axes] = spec.split(':');
    if (!axes) return { family, variants: [variant('400')] };
    const [names, list] = axes.split('@');
    if (!list || !['wght', 'ital,wght'].includes(names)) throw new Error(`Unsupported Google Fonts request: ${url}`);
    return { family, variants: list.split(';').map(variant) };
  });
}

/** Copies one font family's files and returns the @font-face rules that load them. */
function bundleFont({ family, variants }, themes) {
  const id = family.toLowerCase().replaceAll(' ', '-');
  const source = join(modules, '@fontsource', id);
  if (!existsSync(source)) throw new Error(`Add @fontsource/${id} to package.json to bundle "${family}".`);
  write(join(themes, 'fonts', id, 'LICENSE.txt'), text(join(source, 'LICENSE')));
  let rules = '';
  for (const { weight, style } of variants) {
    for (const subset of SUBSETS) {
      const css = join(source, `${subset}-${weight}${style === 'italic' ? '-italic' : ''}.css`);
      if (!existsSync(css)) {
        if (subset === 'latin') throw new Error(`${family} has no ${weight} ${style} file.`);
        continue;
      }
      const file = `${id}-${subset}-${weight}-${style}.woff2`;
      const range = text(css).match(/unicode-range:\s*([^;}]+)/)?.[1].replace(/\s+/g, '');
      write(join(themes, 'fonts', id, file), readFileSync(join(source, 'files', file)));
      rules += `@font-face{font-family:"${family}";font-style:${style};font-weight:${weight};font-display:swap;`
        + `src:url(../fonts/${id}/${file}) format("woff2")${range ? `;unicode-range:${range}` : ''}}`;
    }
  }
  return rules;
}

/** Makes a stylesheet self-contained: bundled fonts, no source map link and no remote files. */
function selfContain(css, name, themes) {
  const result = css
    .replace(/@import\s*(?:url\()?["']?(https:\/\/fonts\.googleapis\.com\/[^)"']+)["']?\)?;?/g,
      (_, url) => parseGoogleFonts(url).map(font => bundleFont(font, themes)).join(''))
    .replace(/\n?\/\*# sourceMappingURL=.*?\*\//g, '')
    .trimEnd() + '\n';
  const remote = result.match(/@import[^;]*|url\(["']?(?:https?:)?\/\/[^)]*\)/);
  if (remote) throw new Error(`${name} still loads a remote file: ${remote[0]}`);
  return result;
}

function compileCustom(folder) {
  const entry = ['variables', 'bootstrap/scss/bootstrap', 'bootswatch'].map(file => `@import "${file}";`).join('\n');
  return sass.compileString(entry, {
    style: 'compressed',
    url: pathToFileURL(join(folder, 'entry.scss')),
    loadPaths: [folder, modules],
    quietDeps: true,
    // Bootstrap 5.3 itself is written with @import, so its themes have to be as well.
    silenceDeprecations: ['import'],
  }).css;
}

function build(themes, catalogPath, customRoot) {
  const { bootswatch } = JSON.parse(text(join(here, 'themes.json')));
  const version = require('bootswatch/package.json').version;
  const catalog = [];
  const contract = text(join(here, 'spk/contract.json'));
  const structure = text(join(here, 'spk/structure.css'));
  write(join(themes, CONTRACT), contract);
  const spk = (slug, name, css) => {
    const fixes = join(here, 'spk/fixes', `${slug}.css`);
    const result = sass.compileString(generate(css, existsSync(fixes) ? `${structure}\n${text(fixes)}` : structure), { syntax: 'css', style: 'compressed' }).css.trimEnd() + '\n';
    const { missing, unknown } = compare(result, JSON.parse(contract));
    if (missing.length) throw new Error(`The spk- stylesheet for ${name} does not define: ${missing.join(', ')}`);
    if (unknown.length) throw new Error(`The spk- stylesheet for ${name} uses unknown classes: ${unknown.join(', ')}`);
    return result;
  };
  const add = (slug, entry, css) => {
    if (!/^[a-z0-9]+(-[a-z0-9]+)*$/.test(slug) || RESERVED.includes(slug)) throw new Error(`Invalid theme folder name: ${slug}`);
    if (!entry.name || !entry.description) throw new Error(`${slug} needs a name and a description.`);
    if (catalog.some(item => item.slug === slug || item.name.toLowerCase() === entry.name.toLowerCase())) throw new Error(`Duplicate theme: ${entry.name}`);
    const bootstrap = selfContain(css, entry.name, themes);
    write(join(themes, slug, 'bootstrap.min.css'), bootstrap);
    write(join(themes, slug, 'spk.min.css'), spk(slug, entry.name, bootstrap));
    catalog.push({ slug, ...entry });
  };

  for (const { name, description } of bootswatch) {
    const slug = name.toLowerCase();
    add(slug, { name, description, source: `Bootswatch ${version}`, preview: `https://bootswatch.com/${slug}/` },
      text(join(modules, 'bootswatch/dist', slug, 'bootstrap.min.css')));
  }
  const custom = existsSync(customRoot) ? readdirSync(customRoot, { withFileTypes: true }).filter(item => item.isDirectory()) : [];
  for (const { name: slug } of custom.sort((a, b) => (a.name < b.name ? -1 : 1))) {
    const folder = join(customRoot, slug);
    const { name, description, preview } = JSON.parse(text(join(folder, 'theme.json')));
    add(slug, { name, description, source: 'Make Bold Solutions', ...(preview && { preview }) }, compileCustom(folder));
    if (existsSync(join(folder, 'fonts'))) cpSync(join(folder, 'fonts'), join(themes, slug, 'fonts'), { recursive: true });
  }

  for (const name of ['bootstrap', 'bootswatch']) {
    write(join(themes, 'licenses', `${name}.txt`), text(join(modules, name, 'LICENSE')));
  }
  write(catalogPath, JSON.stringify(catalog, null, 2) + '\n');
  return catalog;
}

const files = root => existsSync(root)
  ? readdirSync(root, { recursive: true, withFileTypes: true }).filter(item => item.isFile())
    .map(item => relative(root, join(item.parentPath, item.name)).replaceAll('\\', '/')).sort()
  : [];

const customRoot = args.custom ? resolve(args.custom) : join(here, 'custom');
const targetThemes = join(packageRoot, 'wwwroot/themes');
const targetCatalog = join(packageRoot, 'Themes/catalog.json');

if (args.check) {
  const temp = mkdtempSync(join(tmpdir(), 'bootswatch-themes-'));
  try {
    build(join(temp, 'themes'), join(temp, 'catalog.json'), customRoot);
    const expected = files(join(temp, 'themes'));
    const actual = files(targetThemes);
    const stale = [...new Set([...expected, ...actual])].filter(file => !expected.includes(file) || !actual.includes(file)
      || !readFileSync(join(temp, 'themes', file)).equals(readFileSync(join(targetThemes, file))));
    if (!existsSync(targetCatalog) || text(targetCatalog) !== text(join(temp, 'catalog.json'))) stale.push('catalog.json');
    if (stale.length) {
      console.error(`Bundled themes are out of date. Run "npm run build --prefix eng/themes".\n${stale.join('\n')}`);
      process.exitCode = 1;
    } else console.log(`Verified ${expected.length} bundled theme files.`);
  } finally { rmSync(temp, { recursive: true, force: true }); }
} else {
  const themes = args.out ? join(resolve(args.out), 'themes') : targetThemes;
  // The default folder holds only generated files. Never clear a folder the caller chose.
  if (!args.out) rmSync(themes, { recursive: true, force: true });
  const catalog = build(themes, args.out ? join(resolve(args.out), 'catalog.json') : targetCatalog, customRoot);
  console.log(`Built ${catalog.length} themes in ${themes}.`);
}
