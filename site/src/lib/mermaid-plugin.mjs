/**
 * Remark plugin that converts ```mermaid fenced code blocks into Signal Atlas
 * diagram frames before Expressive Code turns them into static code blocks.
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
      value: `<figure class="sa-mermaid-frame" data-mermaid-diagram><figcaption class="sa-mermaid-bar"><span class="sa-mermaid-code">SIGNAL SCHEMATIC</span><span class="sa-mermaid-status">TOPOLOGY TRACE</span></figcaption><div class="sa-mermaid-stage" data-mermaid-source="${escaped}"><pre class="sa-mermaid-fallback"><code>${escaped}</code></pre></div></figure>`,
    };
    return;
  }

  if (Array.isArray(node.children)) {
    for (let i = 0; i < node.children.length; i += 1) {
      walk(node.children[i], i, node);
    }
  }
}

export function remarkSignalMermaid() {
  return (tree) => {
    walk(tree, null, null);
  };
}
