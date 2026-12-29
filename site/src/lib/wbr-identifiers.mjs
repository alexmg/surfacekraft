/**
 * Rehype plugin that inserts <wbr> break opportunities after dots inside
 * dot-delimited identifiers in docs headings and inline <code> elements
 * (outside <pre> blocks) so long .NET namespaces wrap cleanly on narrow screens.
 */
const DOT_IDENT = /[A-Za-z0-9_]+\.[A-Za-z0-9_.]+/g;

function splitDots(text) {
  if (!text || !text.includes('.')) return null;
  DOT_IDENT.lastIndex = 0;
  if (!DOT_IDENT.test(text)) return null;
  DOT_IDENT.lastIndex = 0;

  const nodes = [];
  let last = 0;
  let match;
  while ((match = DOT_IDENT.exec(text)) !== null) {
    if (match.index > last) {
      nodes.push({ type: 'text', value: text.slice(last, match.index) });
    }
    const parts = match[0].split('.');
    parts.forEach((part, idx) => {
      nodes.push({ type: 'text', value: idx === parts.length - 1 ? part : `${part}.` });
      if (idx < parts.length - 1) {
        nodes.push({ type: 'element', tagName: 'wbr', properties: {}, children: [] });
      }
    });
    last = match.index + match[0].length;
  }
  if (last < text.length) {
    nodes.push({ type: 'text', value: text.slice(last) });
  }
  return nodes;
}

function walk(node, inPre, inTarget) {
  if (!node || !Array.isArray(node.children)) return;
  const tag = node.type === 'element' ? node.tagName : '';
  const nextPre = inPre || tag === 'pre';
  const nextTarget =
    !nextPre && (inTarget || tag === 'code' || tag === 'h1' || tag === 'h2' || tag === 'h3' || tag === 'h4');

  const out = [];
  let changed = false;
  for (const child of node.children) {
    if (nextTarget && child.type === 'text') {
      const replacement = splitDots(child.value);
      if (replacement) {
        out.push(...replacement);
        changed = true;
        continue;
      }
    }
    walk(child, nextPre, nextTarget);
    out.push(child);
  }
  if (changed) {
    node.children = out;
  }
}

export function rehypeWbrIdentifiers() {
  return (tree) => {
    walk(tree, false, false);
  };
}
