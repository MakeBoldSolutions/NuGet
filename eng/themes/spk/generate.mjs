// Turns a finished Bootstrap theme into a stylesheet for spk- classes. It copies the theme's own rules to the matching
// spk- classes, so details such as Sketchy's borders survive. Everything else is dropped.
import postcss from 'postcss';
import parser from 'postcss-selector-parser';

const notDisplay = ['display', 'position', 'width'];

// Bootstrap class -> the selector that takes over its rules. `skip` leaves out declarations that would
// fight the spk- layout, and `variables` copies only custom properties.
const MAP = {
  btn: { to: '.spk-btn' },
  'btn-primary': { to: '.spk-btn--primary' },
  'btn-danger': { to: '.spk-btn--danger' },
  'btn-sm': { to: '.spk-btn--small' },
  'form-control': { to: '.spk-input' },
  'form-select': { to: '.spk-select' },
  'form-label': { to: '.spk-label' },
  'is-invalid': { to: '[aria-invalid="true"]' },
  'invalid-feedback': { to: '.spk-error', skip: ['display'] },
  table: { to: '.spk-table' },
  card: { to: '.spk-card' },
  modal: { to: '.spk-dialog', variables: true },
  'modal-content': { to: '.spk-dialog', skip: notDisplay },
  badge: { to: '.spk-badge' },
  'text-bg-secondary': { to: '.spk-badge' },
  alert: { to: '.spk-alert' },
  'alert-success': { to: '.spk-alert--success' },
  'alert-danger': { to: '.spk-alert--danger' },
  'list-group': { to: '.spk-list' },
  'list-group-item': { to: ':is(.spk-list > li)' },
  navbar: { to: '.spk-header' },
  'navbar-brand': { to: '.spk-brand' },
  'navbar-nav': { to: '.spk-nav', variables: true },
  'nav-link': { to: ':is(.spk-nav a)' },
  active: { to: '[aria-current]' },
  lead: { to: '.spk-lead' },
  'visually-hidden': { to: '.spk-visually-hidden' },
  'visually-hidden-focusable': { to: '.spk-skip-link' },
};

/** Rewrites one selector, or returns null when it needs a Bootstrap class that has no spk- match. */
function convert(selector) {
  const used = [];
  let keep = true;
  const tree = parser(root => {
    // Nothing on an spk- page has an unmapped class, so :not(.unmapped) is always true.
    root.walkPseudos(pseudo => {
      if (pseudo.value !== ':not') return;
      let unmapped = false;
      pseudo.walkClasses(node => { unmapped ||= !(node.value in MAP); });
      if (!unmapped) return;
      const alone = [pseudo.prev(), pseudo.next()].every(node => !node || node.type === 'combinator');
      if (alone) pseudo.replaceWith(parser.universal()); else pseudo.remove();
    });
    root.walkClasses(node => {
      const match = MAP[node.value];
      if (!match) { keep = false; return; }
      used.push(match);
      const raw = parser.tag({ value: match.to });
      raw.spaces = node.spaces;
      node.replaceWith(raw);
    });
  }).processSync(selector);
  return keep ? { selector: tree, used } : null;
}

function findValue(root, wanted, property) {
  let value;
  root.walkRules(rule => {
    if (rule.selectors.includes(wanted)) rule.walkDecls(property, decl => { value = decl.value; });
  });
  return value;
}

/**
 * Repeats every dark rule for pages that do not set data-bs-theme, so those follow the system setting without a
 * script. Each copy sits right after its original with the same specificity, so the order of the rules still decides.
 */
function followSystem(css) {
  const root = postcss.parse(css);
  const dark = /^\[data-bs-theme="?dark"?\]/;
  const rules = [];
  root.walkRules(rule => { if (rule.selectors.some(selector => dark.test(selector))) rules.push(rule); });
  for (const rule of rules) {
    const selectors = rule.selectors.filter(selector => dark.test(selector))
      .map(selector => selector.replace(dark, ':where(:root):not([data-bs-theme])'));
    const block = postcss.atRule({ name: 'media', params: '(prefers-color-scheme: dark)', nodes: [] });
    block.append(rule.clone({ selector: selectors.join(',') }));
    rule.after(block);
  }
  return root.toString();
}

/**
 * @param {string} css a complete Bootstrap theme
 * @param {string} structure the shared layout rules, then any fixes for this theme
 */
export function generate(css, structure) {
  const source = postcss.parse(css);
  const output = postcss.root();
  const onPrimary = findValue(source, '.btn-primary', '--bs-btn-color') ?? '#fff';
  const panel = findValue(source, '.card', '--bs-card-bg') ?? 'var(--bs-body-bg)';
  const headingFont = findValue(source, 'h1', 'font-family') ?? 'inherit';

  const copy = (container, target) => container.each(node => {
    if (node.type === 'rule') {
      const plain = [];
      for (const selector of node.selectors) {
        const result = convert(selector);
        if (!result) continue;
        const limits = result.used.filter(item => item.skip || item.variables);
        if (!limits.length) { plain.push(result.selector); continue; }
        const rule = postcss.rule({ selector: result.selector });
        node.each(decl => {
          if (decl.type !== 'decl') return;
          if (limits.some(item => item.variables ? !decl.prop.startsWith('--') : item.skip.includes(decl.prop))) return;
          rule.append(decl.clone());
        });
        if (rule.nodes?.length) target.append(rule);
      }
      if (plain.length) target.append(node.clone({ selector: plain.join(',') }));
    } else if (node.type === 'atrule' && ['media', 'supports'].includes(node.name)) {
      const block = postcss.atRule({ name: node.name, params: node.params, nodes: [] });
      copy(node, block);
      if (block.nodes.length) target.append(block);
    } else if (node.type === 'atrule' && node.name === 'font-face') target.append(node.clone());
    else if (node.type === 'comment' && node.text.startsWith('!')) target.append(node.clone());
  });
  copy(source, output);

  const tokens = `:root{
    --spk-color-primary:var(--bs-primary);--spk-color-on-primary:${onPrimary};
    --spk-color-surface:var(--bs-body-bg);--spk-color-panel:${panel};
    --spk-color-text:var(--bs-body-color);--spk-color-muted:color-mix(in srgb,var(--bs-body-color) 85%,var(--bs-body-bg));
    --spk-color-border:var(--bs-border-color);--spk-color-danger:color-mix(in srgb,var(--bs-danger) 45%,var(--bs-body-color));
    --spk-color-success:color-mix(in srgb,var(--bs-success) 45%,var(--bs-body-color));--spk-color-focus:var(--bs-link-color);
    --spk-font-body:var(--bs-body-font-family);--spk-font-heading:${headingFont};
    --spk-space:1rem;--spk-radius:var(--bs-border-radius);--spk-shadow:var(--bs-box-shadow)}`;
  return followSystem(`${output.toString()}\n${tokens}\n${structure}`);
}

/** Returns the contract entries a stylesheet lacks, and the classes it uses that are not in the contract. */
export function compare(css, contract) {
  const tokens = new Set();
  const classes = new Set();
  postcss.parse(css).walk(node => {
    if (node.type === 'decl' && node.prop.startsWith('--spk-')) tokens.add(node.prop.slice(6));
    if (node.type === 'rule') parser(root => root.walkClasses(item => { classes.add(item.value); })).processSync(node.selector);
  });
  const allowed = Object.values(contract.classes).flat();
  return {
    missing: [...contract.tokens.filter(name => !tokens.has(name)), ...allowed.filter(name => !classes.has(name))],
    unknown: [...classes].filter(name => !allowed.includes(name)),
  };
}
