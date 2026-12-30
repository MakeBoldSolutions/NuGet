import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { createHash } from "node:crypto";

const here = path.dirname(fileURLToPath(import.meta.url));
export const root = path.resolve(here, "../../..");
const siteRoot = path.join(root, "docs/site");
const provenance = JSON.parse(fs.readFileSync(path.join(root, "docs/documentation-sources.json"), "utf8"));
for (const record of provenance.imports) {
  const digest = createHash("sha256").update(fs.readFileSync(path.join(root, record.preserved))).digest("hex");
  if (digest !== record.sha256) throw new Error("Imported documentation snapshot changed: " + record.preserved);
}
const artifacts = path.join(root, "artifacts");
const input = path.join(artifacts, "docs-input");
const output = path.join(artifacts, "docs-site");
fs.mkdirSync(artifacts, { recursive: true });
for (const directory of [input, output]) {
  if (path.dirname(path.resolve(directory)) !== path.resolve(artifacts) ||
      fs.existsSync(directory) && fs.lstatSync(directory).isSymbolicLink()) throw new Error("Unsafe documentation output directory.");
  fs.rmSync(directory, { recursive: true, force: true });
}
fs.mkdirSync(input, { recursive: true });
const version = fs.readFileSync(path.join(root, "eng/Version.props"), "utf8").match(/<SuiteVersion>([^<]+)<\/SuiteVersion>/)[1];
const catalog = JSON.parse(fs.readFileSync(path.join(root, "eng/packages.json"), "utf8")).packages;
const apiRoot = path.join(artifacts, "docs-api");
const apiStats = JSON.parse(fs.readFileSync(path.join(apiRoot, "api-manifest.json"), "utf8"));
if (apiStats.length !== catalog.length || catalog.some(item => !apiStats.some(api => api.id === item.id))) throw new Error("Build API reference for all eleven packages before building the site.");
function copy(source, target) {
  fs.mkdirSync(path.dirname(target), { recursive: true });
  fs.cpSync(source, target, { recursive: true });
}
copy(path.join(siteRoot, "_includes"), path.join(input, "_includes"));
copy(path.join(siteRoot, "assets"), path.join(input, "assets"));
copy(path.join(root, "docs/branding/make-bold-solutions.ico"), path.join(input, "favicon.ico"));
copy(path.join(root, "ui/ApiTestSpark/src/public/favicon.svg"), path.join(input, "favicon.svg"));
copy(path.join(root, "docs/branding/make-bold-solutions.png"), path.join(input, "assets/make-bold-solutions.png"));
const prismRoot = path.join(siteRoot, "node_modules/prismjs");
let prism = fs.readFileSync(path.join(prismRoot, "prism.js"), "utf8");
for (const language of ["csharp", "javascript", "json", "powershell", "bash", "yaml"]) {
  prism += "\n" + fs.readFileSync(path.join(prismRoot, "components/prism-" + language + ".js"), "utf8");
}
fs.writeFileSync(path.join(input, "assets/prism.js"), prism);
copy(path.join(prismRoot, "themes/prism-tomorrow.css"), path.join(input, "assets/prism.css"));
copy(path.join(prismRoot, "LICENSE"), path.join(input, "assets/Prism-LICENSE.txt"));
fs.mkdirSync(path.join(input, "_data"));
fs.writeFileSync(path.join(input, "_data/site.json"), JSON.stringify({
  url: "https://nuget.makeboldspark.com", version,
  description: "Documentation for all eleven Make Bold Solutions NuGet packages: installation, examples, migration and complete API reference.",
  publicTypes: apiStats.reduce((sum, entry) => sum + entry.publicTypes, 0),
  publicMembers: apiStats.reduce((sum, entry) => sum + entry.declaredPublicMembers, 0)
}, null, 2));
fs.writeFileSync(path.join(input, "_data/catalog.json"), JSON.stringify(catalog));
fs.writeFileSync(path.join(input, "_data/apiStats.json"), JSON.stringify(apiStats));
fs.writeFileSync(path.join(input, "CNAME"), "nuget.makeboldspark.com\n");
fs.writeFileSync(path.join(input, ".nojekyll"), "");
fs.writeFileSync(path.join(input, "robots.txt"), "User-agent: *\nAllow: /\nSitemap: https://nuget.makeboldspark.com/sitemap.xml\n");

const examples = fs.readFileSync(path.join(root, "eng/DocsApi/Examples.cs"), "utf8");
function snippet(name) {
  const lines = examples.split(/\r?\n/);
  const first = lines.findIndex(line => line.trim() === "#region " + name);
  if (first < 0) throw new Error("Unknown compiled snippet: " + name);
  let depth = 1;
  const content = [];
  for (const line of lines.slice(first + 1)) {
    if (line.trim().startsWith("#region")) depth++;
    if (line.trim() === "#endregion") depth--;
    if (!depth) break;
    if (!line.trim().startsWith("#region") && !line.trim().startsWith("#endregion")) content.push(line);
  }
  if (depth) throw new Error("Unclosed snippet: " + name);
  const indent = Math.min(...content.filter(line => line.trim()).map(line => line.match(/^\s*/)[0].length));
  return "```csharp\n" + content.map(line => line.slice(indent)).join("\n") + "\n```";
}
const rootLinks = {
  "README.md": "/contributing/",
  "VERIFICATION.md": "/contributing/verification/",
  "MIGRATION-5.0.md": "/guides/migration/",
  "RELEASE-NOTES.md": "/releases/",
  "PUBLISHING.md": "/contributing/publishing/",
  "BRANDING.md": "/about/"
};
function transform(content, source) {
  return content.replace(/\{\{\s*(?:site|suite)\.version\s*\}\}/g, version)
    .replace(/<!--\s*snippet:([a-z-]+)\s*-->/g, (_, name) => snippet(name))
    .replace(/(?<!!)\[([^\]]+)\]\(([^)]+)\)/g, (whole, label, target) => {
      if (/^(?:https?:|mailto:|tel:|\/|#)/.test(target)) return whole;
      const [file, fragment] = target.split("#");
      const mapped = rootLinks[path.basename(file)];
      if (mapped) return "[" + label + "](" + mapped + (fragment ? "#" + fragment : "") + ")";
      if (!source) return whole;
      const resolved = path.posix.normalize(path.posix.join(path.posix.dirname(source), file));
      return "[" + label + "](https://github.com/MakeBoldSolutions/NuGet/blob/main/" + resolved + (fragment ? "#" + fragment : "") + ")";
    });
}
function walk(directory) {
  return fs.readdirSync(directory, { withFileTypes: true }).flatMap(entry =>
    entry.isDirectory() ? walk(path.join(directory, entry.name)) : [path.join(directory, entry.name)]);
}
function markdown(relative, title, body, data = {}) {
  const metadata = { layout: "layouts/doc.njk", title, tags: ["docs"], ...data };
  const header = Object.entries(metadata).map(([key, value]) => key + ": " + JSON.stringify(value)).join("\n");
  const destination = path.join(input, relative);
  fs.mkdirSync(path.dirname(destination), { recursive: true });
  fs.writeFileSync(destination, "---\n" + header + "\n---\n\n" + transform(body, data.source));
}
for (const file of walk(path.join(siteRoot, "content"))) {
  const relative = path.relative(path.join(siteRoot, "content"), file);
  const destination = path.join(input, relative);
  fs.mkdirSync(path.dirname(destination), { recursive: true });
  fs.writeFileSync(destination, transform(fs.readFileSync(file, "utf8"), "docs/site/content/" + relative.replaceAll("\\", "/")));
}
for (const item of catalog) {
  const folder = path.dirname(item.project);
  const readme = fs.readdirSync(path.join(root, folder)).find(name => /^README.*\.md$/i.test(name));
  let body = fs.readFileSync(path.join(root, folder, readme), "utf8")
    .replace(/<!-- package-branding:start -->[\s\S]*?<!-- package-branding:end -->\s*/g, "")
    .replace(/^# [^\n]+\n+/, "");
  body = body.replaceAll("https://httpclientutility.makeboldspark.com/", "https://nuget.makeboldspark.com/packages/http-client/");
  markdown("packages/" + item.docsSlug + "/index.md", item.id, body, {
    package: item.docsSlug, section: "overview", order: 0, source: folder + "/" + readme,
    description: item.description
  });
}
for (const file of walk(apiRoot).filter(file => file.endsWith(".md"))) {
  const relative = path.relative(apiRoot, file);
  copy(file, path.join(input, relative));
}
const operations = [
  ["src/WebSpark.HttpClientUtility/Documentation/ErrorHandlingStrategy.md", "packages/http-client/error-handling.md", "Error handling and logging"],
  ["docs/MIGRATION-5.0.md", "guides/migration.md", "Migration to the coordinated suite"],
  ["docs/RELEASE-NOTES.md", "releases/index.md", "Release notes"],
  ["README.md", "contributing/index.md", "Build and contribute"],
  ["VERIFICATION.md", "contributing/verification.md", "Verification and compatibility"],
  ["docs/PUBLISHING.md", "contributing/publishing.md", "Publishing the package suite"]
];
for (const [source, relative, title] of operations) {
  const body = fs.readFileSync(path.join(root, source), "utf8").replace(/^# [^\n]+\n+/, "");
  markdown(relative, title, body, { source, ...(relative.startsWith("packages/http-client/") ? { package: "http-client", order: 30 } : {}) });
}
let licenses = "\n## Original package licenses\n\n";
for (const item of catalog) {
  const license = fs.readFileSync(path.join(root, path.dirname(item.project), "LICENSE.txt"), "utf8").replace(/^\uFEFF/, "");
  licenses += "### " + item.id + "\n\n```text\n" + license.trim() + "\n```\n\n";
}
const about = path.join(input, "about/index.md");
fs.appendFileSync(about, licenses);
// Keep bookmarked routes useful after the old hosts redirect to this site.
const legacy = JSON.parse(fs.readFileSync(path.join(siteRoot, "legacy-routes.json"), "utf8"));
const aliases = new Map([["/packages/http-client/about/", "/about/"]]);
for (const name of ["Index", "index", "Index.md", "index.md"]) aliases.set("/packages/task-list-processor/" + name + "/", "/packages/task-list-processor/");
for (const name of ["Search", "search"]) aliases.set("/packages/task-list-processor/" + name + "/", "/search/");
for (const entry of legacy.taskDocuments) {
  for (const name of new Set([entry.path, entry.path.toLowerCase()])) {
    for (const variant of [name, name.replace(/\.md$/i, "")]) {
      aliases.set("/packages/task-list-processor/" + variant + "/", entry.target);
    }
  }
}
let aliasNumber = 0;
for (const [permalink, redirect] of aliases) {
  markdown("legacy/route-" + (++aliasNumber) + ".md", "Documentation has moved",
    "Continue to the [current documentation](" + redirect + "). Your bookmark will redirect automatically.",
    { permalink, redirect, tags: [] });
}
fs.writeFileSync(path.join(input, "_data/legacy.json"), JSON.stringify({ aliases: aliases.size }));
console.log("Prepared unified documentation for suite " + version + " and all eleven packages.");
