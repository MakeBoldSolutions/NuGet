import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../../..");
const output = path.join(root, "artifacts/docs-site");
function walk(directory) {
  return fs.readdirSync(directory, { withFileTypes: true }).flatMap(entry => entry.isDirectory() ? walk(path.join(directory, entry.name)) : [path.join(directory, entry.name)]);
}
function plain(value) {
  return value.replace(/<[^>]*>/g, " ").replace(/&lt;/g, "<").replace(/&gt;/g, ">").replace(/&amp;/g, "&").replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/\s+/g, " ").trim();
}
const pages = [];
for (const file of walk(output).filter(file => file.endsWith(".html"))) {
  const html = fs.readFileSync(file, "utf8");
  if (html.includes('name="robots" content="noindex"')) continue;
  const article = html.match(/<article id="doc-content"[^>]*>([\s\S]*?)<\/article>/)?.[1];
  if (!article) continue;
  const relative = path.relative(output, file).replaceAll("\\", "/");
  const url = "/" + relative.replace(/index\.html$/, "");
  pages.push({
    title: plain(article.match(/<h1[^>]*>([\s\S]*?)<\/h1>/)?.[1] || ""),
    url, text: plain(article).slice(0, 24000),
    package: html.match(/data-package="([^"]*)"/)?.[1] || "", kind: "guide"
  });
}
const symbols = JSON.parse(fs.readFileSync(path.join(root, "artifacts/docs-api/api-symbols.json"), "utf8"));
const entries = [...pages, ...symbols];
fs.writeFileSync(path.join(output, "search-index.json"), JSON.stringify(entries));
const escape = value => value.replaceAll("&", "&amp;").replaceAll("<", "&lt;").replaceAll(">", "&gt;");
fs.writeFileSync(path.join(output, "sitemap.xml"), '<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n'
  + pages.map(page => "<url><loc>" + escape("https://nuget.makeboldspark.com" + page.url) + "</loc></url>").join("\n") + "\n</urlset>\n");
fs.writeFileSync(path.join(output, "docs-manifest.json"), JSON.stringify({
  site: "https://nuget.makeboldspark.com", pages: pages.length, searchEntries: entries.length,
  packages: JSON.parse(fs.readFileSync(path.join(root, "artifacts/docs-api/api-manifest.json"), "utf8"))
}, null, 2) + "\n");
console.log("Indexed " + pages.length + " pages and " + symbols.length + " API symbols.");
