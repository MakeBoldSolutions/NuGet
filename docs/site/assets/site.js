export function rank(entries, query, packageSlug = "") {
  const terms = query.toLowerCase().trim().split(/\s+/).filter(Boolean);
  if (!terms.length) return [];
  return entries.filter(entry => !packageSlug || entry.package === packageSlug).map(entry => {
    const title = entry.title.toLowerCase();
    const text = (entry.text || "").toLowerCase();
    const haystack = title + " " + text + " " + (entry.package || "");
    if (!terms.every(term => haystack.includes(term))) return null;
    const score = terms.reduce((total, term) => total + (title === term ? 100 : title.startsWith(term) ? 30 : title.includes(term) ? 12 : 1), 0)
      + (entry.kind === "guide" ? 3 : 0);
    return { ...entry, score };
  }).filter(Boolean).sort((a, b) => b.score - a.score || a.title.localeCompare(b.title));
}

if (typeof document !== "undefined") {
  const redirect = document.getElementById("doc-content")?.dataset.redirect;
  if (redirect) {
    const destination = new URL(redirect, location.origin);
    destination.search = location.search;
    if (location.hash) destination.hash = location.hash;
    location.replace(destination);
  }
  const themeButton = document.getElementById("theme-toggle");
  function setTheme(theme) {
    document.documentElement.dataset.theme = theme;
    themeButton.textContent = theme === "dark" ? "Light" : "Dark";
    themeButton.setAttribute("aria-pressed", String(theme === "dark"));
  }
  let savedTheme;
  try { savedTheme = localStorage.getItem("makebold-docs-theme"); } catch { /* Storage can be disabled. */ }
  setTheme(savedTheme || (matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light"));
  themeButton.addEventListener("click", () => {
    const theme = document.documentElement.dataset.theme === "dark" ? "light" : "dark";
    setTheme(theme);
    try { localStorage.setItem("makebold-docs-theme", theme); } catch { /* The current page still changes. */ }
  });
  const menu = document.getElementById("menu-toggle");
  const sidebar = document.getElementById("sidebar");
  menu.addEventListener("click", () => {
    const open = sidebar.classList.toggle("is-open");
    menu.setAttribute("aria-expanded", String(open));
    // On phones the menu opens below the header, which sits lower while the family bar is in view.
    sidebar.style.top = open ? document.querySelector(".site-header").getBoundingClientRect().bottom + "px" : "";
  });
  document.addEventListener("keydown", event => {
    if (event.key === "Escape") {
      sidebar.classList.remove("is-open");
      menu.setAttribute("aria-expanded", "false");
      sidebar.style.top = "";
    }
  });
  for (const pre of document.querySelectorAll("pre")) {
    const code = pre.querySelector("code");
    if (!code) continue;
    const button = document.createElement("button");
    button.type = "button";
    button.className = "copy-code";
    button.textContent = "Copy";
    button.setAttribute("aria-label", "Copy code example");
    button.addEventListener("click", async () => {
      try {
        await navigator.clipboard.writeText(code.textContent);
        button.textContent = "Copied";
        setTimeout(() => { button.textContent = "Copy"; }, 1800);
      } catch {
        const range = document.createRange();
        range.selectNodeContents(code);
        getSelection().removeAllRanges();
        getSelection().addRange(range);
        button.textContent = "Code selected";
      }
    });
    pre.append(button);
  }
  const search = document.getElementById("docs-search");
  if (search) {
    const query = document.getElementById("search-query");
    const filter = document.getElementById("search-package");
    const status = document.getElementById("search-status");
    const results = document.getElementById("search-results");
    const parameters = new URLSearchParams(location.search);
    query.value = parameters.get("q") || "";
    filter.value = parameters.get("package") || "";
    let index;
    async function run() {
      if (!query.value.trim()) {
        status.textContent = "Enter a package, feature, type or member name.";
        results.replaceChildren();
        return;
      }
      status.textContent = "Searching…";
      try {
        index ||= fetch("/search-index.json").then(response => {
          if (!response.ok) throw new Error("Index unavailable");
          return response.json();
        });
        const entries = await index;
        const found = rank(entries, query.value, filter.value);
        const fragment = document.createDocumentFragment();
        for (const entry of found.slice(0, 60)) {
          const card = document.createElement("section");
          card.className = "search-result";
          const kind = document.createElement("span");
          kind.className = "result-kind";
          kind.textContent = [entry.kind === "member" || entry.kind === "type" ? "API " + entry.kind : "Guide", entry.package].filter(Boolean).join(" · ");
          const heading = document.createElement("h2");
          const link = document.createElement("a");
          link.href = entry.url;
          link.textContent = entry.title;
          heading.append(link);
          const excerpt = document.createElement("p");
          excerpt.textContent = (entry.text || "").slice(0, 220);
          card.append(kind, heading, excerpt);
          fragment.append(card);
        }
        results.replaceChildren(fragment);
        status.textContent = found.length + " results" + (found.length > 60 ? " — showing the first 60" : "");
        const url = new URL(location.href);
        url.searchParams.set("q", query.value);
        if (filter.value) url.searchParams.set("package", filter.value); else url.searchParams.delete("package");
        history.replaceState(null, "", url);
      } catch {
        status.textContent = "Search is unavailable. Browse the package navigation or API index.";
      }
    }
    search.addEventListener("submit", event => { event.preventDefault(); void run(); });
    filter.addEventListener("change", () => { void run(); });
    if (query.value.trim()) void run();
  }
}
