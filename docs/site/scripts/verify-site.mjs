import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { rank } from "../assets/site.js";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../../..");
const output = path.join(root, "artifacts/docs-site");
const catalog = JSON.parse(fs.readFileSync(path.join(root, "eng/packages.json"), "utf8")).packages;
const entries = JSON.parse(fs.readFileSync(path.join(output, "search-index.json"), "utf8"));
const documents = new Map();
function walk(directory) {
  return fs.readdirSync(directory, { withFileTypes: true }).flatMap(entry => entry.isDirectory() ? walk(path.join(directory, entry.name)) : [path.join(directory, entry.name)]);
}
for (const file of walk(output).filter(file => file.endsWith(".html"))) {
  const html = fs.readFileSync(file, "utf8");
  const ids = [...html.matchAll(/\bid="([^"]*)"/g)].map(match => match[1]);
  assert.equal(new Set(ids).size, ids.length, "Duplicate anchor ID: " + file);
  documents.set(path.resolve(file), { html, ids: new Set(ids) });
}
const failures = [];
let checked = 0;
for (const [file, { html }] of documents) {
  assert.ok(html.toLowerCase().startsWith("<!doctype html>"), "Missing doctype: " + file);
  assert.equal([...html.matchAll(/<h1(?:\s|>)/g)].length, 1, "Every page needs exactly one H1: " + file);
  assert.ok(html.includes("Mark Hazleton") && html.includes("Make Bold Solutions"), "Missing author credits: " + file);
  assert.ok(!html.includes("{{") && !html.includes("{%"), "Unresolved template expression: " + file);
  for (const match of html.matchAll(/\b(?:href|src)="([^"]*)"/g)) {
    const target = match[1].replaceAll("&amp;", "&");
    const sourceUrl = target.match(/^https:\/\/github\.com\/MakeBoldSolutions\/NuGet\/(?:blob|tree)\/main\/([^?#]+)/);
    if (sourceUrl) {
      if (!fs.existsSync(path.join(root, decodeURIComponent(sourceUrl[1])))) failures.push("Missing repository source: " + target);
      checked++;
      continue;
    }
    if (!target || /^(?:https?:|mailto:|tel:|data:)/.test(target)) continue;
    const base = "https://nuget.makeboldspark.com/" + path.relative(output, file).replaceAll("\\", "/");
    const url = new URL(target, base);
    let resolved = path.resolve(output, "." + decodeURIComponent(url.pathname));
    if (fs.existsSync(resolved) && fs.statSync(resolved).isDirectory()) resolved = path.join(resolved, "index.html");
    if (!fs.existsSync(resolved)) {
      failures.push(path.relative(output, file) + " -> " + target);
      continue;
    }
    if (url.hash && documents.has(resolved) && !documents.get(resolved).ids.has(decodeURIComponent(url.hash.slice(1)))) failures.push(path.relative(output, file) + " -> missing anchor " + target);
    checked++;
  }
}
for (const item of catalog) {
  assert.ok(documents.has(path.join(output, "packages", item.docsSlug, "index.html")), item.id + " guide");
  assert.ok(documents.has(path.join(output, "api", item.docsSlug, "index.html")), item.id + " API");
  assert.ok(rank(entries, item.id.split(".").at(-1), item.docsSlug).length > 0, item.id + " search");
}
for (const query of ["HttpRequestResult", "FakeHttpResponseHandler", "TaskListProcessorEnhanced", "RemoteApiProfile", "StyleCache", "cancellation"]) {
  assert.ok(rank(entries, query).length > 0, "Search must find " + query);
}
assert.equal(catalog.length, 11);
assert.deepEqual(failures, [], "Broken internal links");
const report = { pages: documents.size, internalLinksChecked: checked, packages: catalog.length, searchEntries: entries.length, brokenLinks: failures };
fs.writeFileSync(path.join(output, "verification.json"), JSON.stringify(report, null, 2) + "\n");
console.log("Verified " + documents.size + " pages, " + checked + " internal links/anchors, all eleven packages and API search.");
