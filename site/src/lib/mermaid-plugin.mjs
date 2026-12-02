/**
 * Remark plugin that converts ```mermaid fenced code blocks into framed
 * sequence schematics before Expressive Code renders them as static blocks.
 */
function escapeHtml(value) {
  return value
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function walk(node, index, parent) {
  if (!node || typeof node !== 'object') return;

  if (node.type === 'code' && node.lang === 'mermaid' && parent && typeof index === 'number') {
    const raw = (node.value || '').trim();
    const escaped = escapeHtml(raw);
    parent.children[index] = {
      type: 'html',
      value: `<figure class="dr-mermaid-frame" data-mermaid-diagram><figcaption class="dr-mermaid-bar"><span class="dr-mermaid-code">SEQUENCE SCHEMATIC</span><span class="dr-mermaid-status">A2UI.NET FLOW</span></figcaption><div class="dr-mermaid-stage" data-mermaid-source="${escaped}"><pre class="dr-mermaid-fallback"><code>${escaped}</code></pre></div></figure>`,
    };
    return;
  }

  if (Array.isArray(node.children)) {
    for (let i = 0; i < node.children.length; i += 1) {
      walk(node.children[i], i, node);
    }
  }
}

export function remarkDarkroomMermaid() {
  return (tree) => {
    walk(tree, null, null);
  };
}
