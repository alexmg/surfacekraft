/**
 * Remark plugin that converts ```mermaid fenced code blocks into framed
 * diagrams before Expressive Code renders them as static blocks.
 */
function escapeHtml(value) {
  return value
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function classifyDiagram(raw) {
  const firstLine = (raw.split('\n').find((line) => line.trim() && !line.trim().startsWith('%%')) || '').trim();
  if (/^sequenceDiagram\b/i.test(firstLine)) {
    return { label: 'SEQUENCE SCHEMATIC', status: 'SURFACEKRAFT FLOW' };
  }
  if (/^(?:flowchart|graph)\b/i.test(firstLine)) {
    const isHorizontal = /\b(?:LR|RL)\b/.test(firstLine);
    return {
      label: isHorizontal ? 'FLOW DIAGRAM' : 'ARCHITECTURE DIAGRAM',
      status: 'INTERACTIVE VECTOR',
    };
  }
  if (/^stateDiagram/i.test(firstLine)) {
    return { label: 'STATE DIAGRAM', status: 'SURFACEKRAFT FLOW' };
  }
  return { label: 'DIAGRAM', status: 'SURFACEKRAFT' };
}

function walk(node, index, parent) {
  if (!node || typeof node !== 'object') return;

  if (node.type === 'code' && node.lang === 'mermaid' && parent && typeof index === 'number') {
    const raw = (node.value || '').trim();
    const escaped = escapeHtml(raw);
    const { label, status } = classifyDiagram(raw);
    parent.children[index] = {
      type: 'html',
      value: `<figure class="sw-mermaid-frame" data-mermaid-diagram><figcaption class="sw-mermaid-bar"><span class="sw-mermaid-code">${label}</span><span class="sw-mermaid-status" data-default-status="${status}">${status}</span></figcaption><div class="sw-mermaid-stage" data-mermaid-source="${escaped}"><pre class="sw-mermaid-fallback"><code>${escaped}</code></pre></div></figure>`,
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
