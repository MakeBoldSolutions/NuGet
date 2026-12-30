import markdownIt from "markdown-it";
import anchor from "markdown-it-anchor";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "../..");
const input = path.join(root, "artifacts/docs-input");
const output = path.join(root, "artifacts/docs-site");

export default function (config) {
  config.addPassthroughCopy({ [path.join(input, "assets")]: "assets" });
  for (const name of ["favicon.ico", "favicon.svg", "CNAME", ".nojekyll", "robots.txt"]) {
    config.addPassthroughCopy({ [path.join(input, name)]: name });
  }
  config.setLibrary("md", markdownIt({ html: true, linkify: true, typographer: false }).use((md) => {
    // Names such as NuGet.org are text. Only complete addresses become links.
    md.linkify.set({ fuzzyLink: false, fuzzyEmail: false });
  }).use(anchor, {
    slugify: text => text.toLowerCase().replace(/[^\p{L}\p{N}\s_-]/gu, "").trim().replace(/\s+/g, "-")
  }));
  config.addCollection("docs", api => api.getFilteredByTag("docs").sort((a, b) =>
    (a.data.order ?? 100) - (b.data.order ?? 100) || a.data.title.localeCompare(b.data.title)));
  config.addFilter("packagePages", (pages, slug) => pages.filter(page => page.data.package === slug && page.data.section !== "api"));
  config.addFilter("toc", html => [...html.matchAll(/<h2[^>]*id="([^"]+)"[^>]*>([\s\S]*?)<\/h2>/g)]
    .map(match => ({ id: match[1], title: match[2].replace(/<[^>]+>/g, "").replace(/&amp;/g, "&").replace(/&lt;/g, "<").replace(/&gt;/g, ">") })));
  return {
    dir: { input, output, includes: "_includes", data: "_data" },
    templateFormats: ["md", "njk"],
    markdownTemplateEngine: false,
    htmlTemplateEngine: "njk"
  };
}
