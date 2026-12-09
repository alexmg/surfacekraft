/**
 * Pure deterministic graph normalization, layout algorithms, and SVG edge geometry.
 * No React, no DOM, no randomness: safe in Node tests, SSR, and streaming updates.
 */

export type GraphTone =
  | "default"
  | "positive"
  | "negative"
  | "warning"
  | "info"
  | "accent";

export type GraphShape = "circle" | "pill" | "box" | "diamond";
export type GraphEdgeStyle = "solid" | "dashed" | "dotted";
export type GraphLayoutMode = "force" | "layered" | "radial" | "grid";
export type GraphDirection = "LR" | "TB" | "RL" | "BT";

export interface RawGraphNode {
  id?: unknown;
  label?: unknown;
  subtitle?: unknown;
  group?: unknown;
  tone?: unknown;
  weight?: unknown;
  shape?: unknown;
}

export interface RawGraphEdge {
  source?: unknown;
  target?: unknown;
  label?: unknown;
  weight?: unknown;
  style?: unknown;
  tone?: unknown;
  bidirectional?: unknown;
}

export interface CleanGraphNode {
  id: string;
  label: string;
  subtitle?: string;
  group?: string;
  tone?: GraphTone;
  weight: number;
  shape: GraphShape;
  width: number;
  height: number;
  radius: number;
}

export interface CleanGraphEdge {
  id: string;
  source: string;
  target: string;
  label?: string;
  weight: number;
  style: GraphEdgeStyle;
  tone?: GraphTone;
  bidirectional: boolean;
  isSelfLoop: boolean;
  hasReverse: boolean;
  parallelIndex: number;
  parallelCount: number;
}

export interface PositionedNode extends CleanGraphNode {
  x: number;
  y: number;
  layer?: number;
}

export interface GraphBounds {
  minX: number;
  minY: number;
  maxX: number;
  maxY: number;
  width: number;
  height: number;
}

export interface GraphLayoutResult {
  nodes: PositionedNode[];
  edges: CleanGraphEdge[];
  groups: string[];
  bounds: GraphBounds;
}

export interface EdgeGeometry {
  d: string;
  labelX: number;
  labelY: number;
}

const VALID_TONES = new Set<string>([
  "default",
  "positive",
  "negative",
  "warning",
  "info",
  "accent",
]);

const VALID_SHAPES = new Set<string>(["circle", "pill", "box", "diamond"]);
const VALID_EDGE_STYLES = new Set<string>(["solid", "dashed", "dotted"]);

const isObj = (v: unknown): v is Record<string, unknown> =>
  !!v && typeof v === "object" && !Array.isArray(v);

const isFinitePos = (v: unknown): v is number =>
  typeof v === "number" && Number.isFinite(v) && v > 0;

function parseTone(v: unknown): GraphTone | undefined {
  return typeof v === "string" && VALID_TONES.has(v)
    ? (v as GraphTone)
    : undefined;
}

function parseShape(v: unknown, fallback: GraphShape): GraphShape {
  return typeof v === "string" && VALID_SHAPES.has(v)
    ? (v as GraphShape)
    : fallback;
}

function parseEdgeStyle(v: unknown): GraphEdgeStyle {
  return typeof v === "string" && VALID_EDGE_STYLES.has(v)
    ? (v as GraphEdgeStyle)
    : "solid";
}

function defaultShapeForLayout(layout: GraphLayoutMode): GraphShape {
  return layout === "force" || layout === "radial" ? "circle" : "pill";
}

function measureNode(
  label: string,
  subtitle: string | undefined,
  shape: GraphShape,
  weightScale: number,
): { width: number; height: number; radius: number } {
  const displayLen = Math.min(label.length, 24);
  const subLen = subtitle ? Math.min(subtitle.length, 26) : 0;
  const maxChars = Math.max(displayLen, Math.ceil(subLen * 0.85));

  if (shape === "circle") {
    const baseR = Math.round((24 + Math.min(maxChars, 14) * 0.7) * weightScale);
    const radius = Math.min(Math.max(baseR, 22), 40);
    return { width: radius * 2, height: radius * 2, radius };
  }

  if (shape === "diamond") {
    const w = Math.round(
      Math.min(Math.max(96, maxChars * 7.6 + 44), 192) * weightScale,
    );
    const h = Math.round((subtitle ? 68 : 56) * weightScale);
    return { width: w, height: h, radius: Math.max(w, h) / 2 };
  }

  // pill and box
  const width = Math.round(
    Math.min(Math.max(104, maxChars * 7.4 + 34), 210) * weightScale,
  );
  const height = Math.round((subtitle ? 50 : 38) * weightScale);
  return { width, height, radius: Math.hypot(width / 2, height / 2) };
}

/**
 * Normalizes raw/streamed node & edge arrays into a clean, deduplicated graph.
 * Drops incomplete items and dangling edges so partial streaming payloads never crash.
 */
export function cleanGraph(
  rawNodes: unknown,
  rawEdges: unknown,
  layout: GraphLayoutMode = "layered",
): { nodes: CleanGraphNode[]; edges: CleanGraphEdge[]; groups: string[] } {
  const defaultShape = defaultShapeForLayout(layout);
  const nodeEntries: Array<{
    id: string;
    label: string;
    subtitle?: string;
    group?: string;
    tone?: GraphTone;
    weight: number;
    shape: GraphShape;
  }> = [];
  const indexById = new Map<string, number>();

  if (Array.isArray(rawNodes)) {
    for (const item of rawNodes) {
      if (!isObj(item)) continue;
      const id = typeof item.id === "string" ? item.id.trim() : "";
      if (!id) continue;
      const label =
        typeof item.label === "string" && item.label.trim()
          ? item.label.trim()
          : id;
      const subtitle =
        typeof item.subtitle === "string" && item.subtitle.trim()
          ? item.subtitle.trim()
          : undefined;
      const group =
        typeof item.group === "string" && item.group.trim()
          ? item.group.trim()
          : undefined;
      const entry = {
        id,
        label,
        subtitle,
        group,
        tone: parseTone(item.tone),
        weight: isFinitePos(item.weight) ? item.weight : 1,
        shape: parseShape(item.shape, defaultShape),
      };
      const existing = indexById.get(id);
      if (existing !== undefined) {
        nodeEntries[existing] = entry;
      } else {
        indexById.set(id, nodeEntries.length);
        nodeEntries.push(entry);
      }
    }
  }

  let minW = Infinity;
  let maxW = -Infinity;
  for (const n of nodeEntries) {
    if (n.weight < minW) minW = n.weight;
    if (n.weight > maxW) maxW = n.weight;
  }
  const hasWeightSpread =
    nodeEntries.length > 1 && Number.isFinite(minW) && maxW > minW;

  const nodes: CleanGraphNode[] = nodeEntries.map((n) => {
    const scale = hasWeightSpread
      ? 0.9 + ((n.weight - minW) / (maxW - minW)) * 0.28
      : 1;
    const dims = measureNode(n.label, n.subtitle, n.shape, scale);
    return { ...n, ...dims };
  });

  const groups: string[] = [];
  const seenGroups = new Set<string>();
  for (const n of nodes) {
    if (n.group && !seenGroups.has(n.group)) {
      seenGroups.add(n.group);
      groups.push(n.group);
    }
  }

  const rawCleanEdges: Array<{
    source: string;
    target: string;
    label?: string;
    weight: number;
    style: GraphEdgeStyle;
    tone?: GraphTone;
    bidirectional: boolean;
  }> = [];

  if (Array.isArray(rawEdges)) {
    for (const item of rawEdges) {
      if (!isObj(item)) continue;
      const source = typeof item.source === "string" ? item.source.trim() : "";
      const target = typeof item.target === "string" ? item.target.trim() : "";
      if (!source || !target) continue;
      if (!indexById.has(source) || !indexById.has(target)) continue;
      rawCleanEdges.push({
        source,
        target,
        label:
          typeof item.label === "string" && item.label.trim()
            ? item.label.trim()
            : undefined,
        weight: isFinitePos(item.weight) ? item.weight : 1,
        style: parseEdgeStyle(item.style),
        tone: parseTone(item.tone),
        bidirectional: item.bidirectional === true,
      });
    }
  }

  const pairCounts = new Map<string, number>();
  const directedSet = new Set<string>();
  for (const e of rawCleanEdges) {
    const key =
      e.source < e.target
        ? `${e.source}\u0000${e.target}`
        : `${e.target}\u0000${e.source}`;
    pairCounts.set(key, (pairCounts.get(key) ?? 0) + 1);
    directedSet.add(`${e.source}\u0000${e.target}`);
  }

  const pairSeen = new Map<string, number>();
  const edges: CleanGraphEdge[] = rawCleanEdges.map((e, i) => {
    const key =
      e.source < e.target
        ? `${e.source}\u0000${e.target}`
        : `${e.target}\u0000${e.source}`;
    const parallelIndex = pairSeen.get(key) ?? 0;
    pairSeen.set(key, parallelIndex + 1);
    const isSelfLoop = e.source === e.target;
    const hasReverse =
      !isSelfLoop && directedSet.has(`${e.target}\u0000${e.source}`);
    return {
      ...e,
      id: `e-${i}-${e.source}-${e.target}`,
      isSelfLoop,
      hasReverse,
      parallelIndex,
      parallelCount: pairCounts.get(key) ?? 1,
    };
  });

  return { nodes, edges, groups };
}

function computeBounds(nodes: PositionedNode[]): GraphBounds {
  if (nodes.length === 0) {
    return { minX: 0, minY: 0, maxX: 400, maxY: 260, width: 400, height: 260 };
  }
  let minX = Infinity;
  let minY = Infinity;
  let maxX = -Infinity;
  let maxY = -Infinity;
  for (const n of nodes) {
    const labelPadBottom = n.shape === "circle" ? 28 : 8;
    const hw = n.width / 2 + 24;
    const hhTop = n.height / 2 + 24;
    const hhBot = n.height / 2 + 20 + labelPadBottom;
    if (n.x - hw < minX) minX = n.x - hw;
    if (n.x + hw > maxX) maxX = n.x + hw;
    if (n.y - hhTop < minY) minY = n.y - hhTop;
    if (n.y + hhBot > maxY) maxY = n.y + hhBot;
  }
  return {
    minX,
    minY,
    maxX,
    maxY,
    width: Math.max(120, maxX - minX),
    height: Math.max(120, maxY - minY),
  };
}

/* ---------------------------------------------------------------- layered */

function layoutLayered(
  nodes: CleanGraphNode[],
  edges: CleanGraphEdge[],
  direction: GraphDirection,
): PositionedNode[] {
  const n = nodes.length;
  if (n === 0) return [];

  const idxOf = new Map<string, number>();
  nodes.forEach((node, i) => idxOf.set(node.id, i));

  // Build adjacency and detect back-edges via deterministic DFS so cycles break cleanly.
  const adj: number[][] = Array.from({ length: n }, () => []);
  for (const e of edges) {
    if (e.isSelfLoop) continue;
    const u = idxOf.get(e.source)!;
    const v = idxOf.get(e.target)!;
    if (!adj[u].includes(v)) adj[u].push(v);
  }

  const color = new Uint8Array(n); // 0=unvisited, 1=active, 2=done
  const dagOut: number[][] = Array.from({ length: n }, () => []);
  const dagIn: number[][] = Array.from({ length: n }, () => []);

  // Prefer roots (in-degree 0) first for natural hierarchy start.
  const rawInDeg = new Int32Array(n);
  for (let u = 0; u < n; u++) {
    for (const v of adj[u]) rawInDeg[v]++;
  }
  const visitOrder = Array.from({ length: n }, (_, i) => i).sort(
    (a, b) => rawInDeg[a] - rawInDeg[b] || a - b,
  );

  const dfs = (u: number) => {
    color[u] = 1;
    for (const v of adj[u]) {
      if (color[v] === 1) continue; // back-edge breaks cycle
      dagOut[u].push(v);
      dagIn[v].push(u);
      if (color[v] === 0) dfs(v);
    }
    color[u] = 2;
  };
  for (const i of visitOrder) {
    if (color[i] === 0) dfs(i);
  }

  // Topological longest-path layer assignment (Kahn's algorithm on acyclic dagOut).
  const inDeg = new Int32Array(n);
  for (let u = 0; u < n; u++) {
    for (const v of dagOut[u]) inDeg[v]++;
  }
  const queue: number[] = [];
  for (let i = 0; i < n; i++) {
    if (inDeg[i] === 0) queue.push(i);
  }
  const layer = new Int32Array(n);
  let head = 0;
  while (head < queue.length) {
    const u = queue[head++];
    for (const v of dagOut[u]) {
      if (layer[u] + 1 > layer[v]) layer[v] = layer[u] + 1;
      inDeg[v]--;
      if (inDeg[v] === 0) queue.push(v);
    }
  }

  let maxLayer = 0;
  for (let i = 0; i < n; i++) {
    if (layer[i] > maxLayer) maxLayer = layer[i];
  }

  const layers: number[][] = Array.from({ length: maxLayer + 1 }, () => []);
  for (let i = 0; i < n; i++) layers[layer[i]].push(i);

  // Two-pass barycenter crossing reduction.
  const orderPos = new Float64Array(n);
  const syncOrder = () => {
    for (const bucket of layers) {
      bucket.forEach((id, pos) => {
        orderPos[id] = pos;
      });
    }
  };
  syncOrder();

  const sortBucketBy = (bucket: number[], neighbors: number[][]) => {
    const score = new Map<number, number>();
    for (const u of bucket) {
      const nb = neighbors[u];
      if (nb.length === 0) {
        score.set(u, orderPos[u]);
      } else {
        let sum = 0;
        for (const v of nb) sum += orderPos[v];
        score.set(u, sum / nb.length);
      }
    }
    bucket.sort(
      (a, b) => (score.get(a) ?? 0) - (score.get(b) ?? 0) || a - b,
    );
  };

  for (let pass = 0; pass < 2; pass++) {
    for (let l = 1; l <= maxLayer; l++) {
      sortBucketBy(layers[l], dagIn);
      syncOrder();
    }
    for (let l = maxLayer - 1; l >= 0; l--) {
      sortBucketBy(layers[l], dagOut);
      syncOrder();
    }
  }

  const horizontal = direction === "LR" || direction === "RL";
  const reversed = direction === "RL" || direction === "BT";
  const layerGap = horizontal ? 92 : 76;
  const siblingGap = horizontal ? 34 : 42;

  const layerPrimarySize = layers.map((bucket) => {
    let maxSize = 0;
    for (const idx of bucket) {
      const s = horizontal ? nodes[idx].width : nodes[idx].height;
      if (s > maxSize) maxSize = s;
    }
    return maxSize;
  });

  const layerCenters: number[] = [];
  let cursor = 0;
  for (let l = 0; l <= maxLayer; l++) {
    const sz = layerPrimarySize[l];
    layerCenters.push(cursor + sz / 2);
    cursor += sz + layerGap;
  }
  const totalPrimary = Math.max(0, cursor - layerGap);

  const coords = new Array<{ x: number; y: number }>(n);
  for (let l = 0; l <= maxLayer; l++) {
    const bucket = layers[l];
    const secondarySizes = bucket.map((idx) => {
      const node = nodes[idx];
      return horizontal
        ? node.height + (node.shape === "circle" ? 26 : 0)
        : node.width;
    });
    const totalSecondary =
      secondarySizes.reduce((s, v) => s + v, 0) +
      Math.max(0, bucket.length - 1) * siblingGap;
    let secCursor = -totalSecondary / 2;
    const rawPrimary = layerCenters[l];
    const primary = reversed ? totalPrimary - rawPrimary : rawPrimary;

    bucket.forEach((idx, bi) => {
      const sec = secCursor + secondarySizes[bi] / 2;
      secCursor += secondarySizes[bi] + siblingGap;
      coords[idx] = horizontal
        ? { x: primary, y: sec }
        : { x: sec, y: primary };
    });
  }

  return nodes.map((node, i) => ({
    ...node,
    x: coords[i].x,
    y: coords[i].y,
    layer: layer[i],
  }));
}

/* ------------------------------------------------------------------ force */

function layoutForce(
  nodes: CleanGraphNode[],
  edges: CleanGraphEdge[],
): PositionedNode[] {
  const n = nodes.length;
  if (n === 0) return [];
  if (n === 1) return [{ ...nodes[0], x: 0, y: 0 }];

  const idxOf = new Map<string, number>();
  nodes.forEach((node, i) => idxOf.set(node.id, i));

  // Deterministic initial ring placement sorted by group so clusters start together.
  const order = Array.from({ length: n }, (_, i) => i).sort((a, b) => {
    const ga = nodes[a].group ?? "";
    const gb = nodes[b].group ?? "";
    return ga.localeCompare(gb) || a - b;
  });

  const initR = Math.max(120, n * 24);
  const px = new Float64Array(n);
  const py = new Float64Array(n);
  order.forEach((nodeIdx, pos) => {
    const angle = (2 * Math.PI * pos) / n - Math.PI / 2;
    const jitter = (pos % 2 === 0 ? 1 : 0.86) * initR;
    px[nodeIdx] = Math.cos(angle) * jitter;
    py[nodeIdx] = Math.sin(angle) * jitter;
  });

  const k = Math.max(125, Math.sqrt((n * 28000) / Math.max(1, n)));
  const k2 = k * k;
  const iterations = 130;
  const dx = new Float64Array(n);
  const dy = new Float64Array(n);

  const edgePairs: Array<[number, number]> = [];
  for (const e of edges) {
    if (e.isSelfLoop) continue;
    edgePairs.push([idxOf.get(e.source)!, idxOf.get(e.target)!]);
  }

  for (let iter = 0; iter < iterations; iter++) {
    dx.fill(0);
    dy.fill(0);
    const temp = k * 0.45 * (1 - iter / (iterations + 8));

    // Repulsive forces + gentle same-group cohesion.
    for (let i = 0; i < n; i++) {
      for (let j = i + 1; j < n; j++) {
        let vx = px[i] - px[j];
        let vy = py[i] - py[j];
        let dist = Math.hypot(vx, vy);
        if (dist < 0.01) {
          vx = (i - j) * 0.5 || 0.5;
          vy = 0.5;
          dist = Math.hypot(vx, vy);
        }
        const rep = k2 / dist;
        const ux = vx / dist;
        const uy = vy / dist;
        dx[i] += ux * rep;
        dy[i] += uy * rep;
        dx[j] -= ux * rep;
        dy[j] -= uy * rep;

        // Soft same-group attraction
        if (nodes[i].group && nodes[i].group === nodes[j].group && dist > k * 0.9) {
          const pull = (dist - k * 0.9) * 0.08;
          dx[i] -= ux * pull;
          dy[i] -= uy * pull;
          dx[j] += ux * pull;
          dy[j] += uy * pull;
        }
      }
    }

    // Attractive forces along edges.
    for (const [u, v] of edgePairs) {
      const vx = px[u] - px[v];
      const vy = py[u] - py[v];
      const dist = Math.hypot(vx, vy) || 0.01;
      const att = (dist * dist) / (k * 1.15);
      const ux = vx / dist;
      const uy = vy / dist;
      dx[u] -= ux * att;
      dy[u] -= uy * att;
      dx[v] += ux * att;
      dy[v] += uy * att;
    }

    // Center gravity so disconnected components stay compact.
    for (let i = 0; i < n; i++) {
      dx[i] -= px[i] * 0.09;
      dy[i] -= py[i] * 0.09;
    }

    // Apply cooled displacement.
    for (let i = 0; i < n; i++) {
      const disp = Math.hypot(dx[i], dy[i]);
      if (disp > 0.001) {
        const step = Math.min(disp, temp);
        px[i] += (dx[i] / disp) * step;
        py[i] += (dy[i] / disp) * step;
      }
    }
  }

  // Deterministic post-pass overlap separation.
  for (let pass = 0; pass < 16; pass++) {
    let moved = false;
    for (let i = 0; i < n; i++) {
      for (let j = i + 1; j < n; j++) {
        const minDx = (nodes[i].width + nodes[j].width) / 2 + 26;
        const minDy = (nodes[i].height + nodes[j].height) / 2 + 30;
        const vx = px[i] - px[j];
        const vy = py[i] - py[j];
        const ox = minDx - Math.abs(vx);
        const oy = minDy - Math.abs(vy);
        if (ox > 0 && oy > 0) {
          moved = true;
          if (ox < oy) {
            const push = (vx >= 0 ? 1 : -1) * (ox / 2 + 1);
            px[i] += push;
            px[j] -= push;
          } else {
            const push = (vy >= 0 ? 1 : -1) * (oy / 2 + 1);
            py[i] += push;
            py[j] -= push;
          }
        }
      }
    }
    if (!moved) break;
  }

  return nodes.map((node, i) => ({
    ...node,
    x: Math.round(px[i] * 10) / 10,
    y: Math.round(py[i] * 10) / 10,
  }));
}

/* ----------------------------------------------------------------- radial */

function layoutRadial(
  nodes: CleanGraphNode[],
  edges: CleanGraphEdge[],
  hubId?: string,
): PositionedNode[] {
  const n = nodes.length;
  if (n === 0) return [];
  if (n === 1) return [{ ...nodes[0], x: 0, y: 0, layer: 0 }];

  const idxOf = new Map<string, number>();
  nodes.forEach((node, i) => idxOf.set(node.id, i));

  const adj: number[][] = Array.from({ length: n }, () => []);
  for (const e of edges) {
    if (e.isSelfLoop) continue;
    const u = idxOf.get(e.source)!;
    const v = idxOf.get(e.target)!;
    if (!adj[u].includes(v)) adj[u].push(v);
    if (!adj[v].includes(u)) adj[v].push(u);
  }

  let root = hubId && idxOf.has(hubId) ? idxOf.get(hubId)! : 0;
  if (!(hubId && idxOf.has(hubId))) {
    for (let i = 1; i < n; i++) {
      if (adj[i].length > adj[root].length) root = i;
    }
  }

  const dist = new Int32Array(n).fill(-1);
  const parent = new Int32Array(n).fill(-1);
  const q: number[] = [root];
  dist[root] = 0;
  let head = 0;
  while (head < q.length) {
    const u = q[head++];
    for (const v of adj[u]) {
      if (dist[v] === -1) {
        dist[v] = dist[u] + 1;
        parent[v] = u;
        q.push(v);
      }
    }
  }

  let maxRing = 0;
  for (let i = 0; i < n; i++) {
    if (dist[i] > maxRing) maxRing = dist[i];
  }
  const outerRing = maxRing + 1;
  for (let i = 0; i < n; i++) {
    if (dist[i] === -1) dist[i] = outerRing;
  }

  const rings = new Map<number, number[]>();
  for (let i = 0; i < n; i++) {
    const r = dist[i];
    const list = rings.get(r) ?? [];
    list.push(i);
    rings.set(r, list);
  }

  const coords = new Array<{ x: number; y: number }>(n);
  const angles = new Float64Array(n);
  coords[root] = { x: 0, y: 0 };
  angles[root] = 0;

  let prevRadius = 0;
  const sortedRings = [...rings.keys()].sort((a, b) => a - b);
  for (const r of sortedRings) {
    if (r === 0) continue;
    const bucket = rings.get(r)!;
    bucket.sort((a, b) => {
      const pa = parent[a] >= 0 ? angles[parent[a]] : Math.PI;
      const pb = parent[b] >= 0 ? angles[parent[b]] : Math.PI;
      return pa - pb || a - b;
    });
    const maxSpan = bucket.reduce(
      (m, idx) => Math.max(m, nodes[idx].width, nodes[idx].height + 24),
      72,
    );
    const circumferenceNeeded = bucket.length * (maxSpan + 24);
    const radius = Math.max(
      prevRadius + 130,
      circumferenceNeeded / (2 * Math.PI),
    );
    prevRadius = radius;

    bucket.forEach((idx, bi) => {
      const angle = (2 * Math.PI * bi) / bucket.length - Math.PI / 2;
      angles[idx] = angle;
      coords[idx] = {
        x: Math.round(Math.cos(angle) * radius * 10) / 10,
        y: Math.round(Math.sin(angle) * radius * 10) / 10,
      };
    });
  }

  return nodes.map((node, i) => ({
    ...node,
    x: coords[i].x,
    y: coords[i].y,
    layer: dist[i],
  }));
}

/* ------------------------------------------------------------------- grid */

function layoutGrid(
  nodes: CleanGraphNode[],
  edges: CleanGraphEdge[],
): PositionedNode[] {
  const n = nodes.length;
  if (n === 0) return [];

  const degree = new Map<string, number>();
  for (const e of edges) {
    degree.set(e.source, (degree.get(e.source) ?? 0) + 1);
    degree.set(e.target, (degree.get(e.target) ?? 0) + 1);
  }

  const order = Array.from({ length: n }, (_, i) => i).sort((a, b) => {
    const ga = nodes[a].group ?? "\uffff";
    const gb = nodes[b].group ?? "\uffff";
    if (ga !== gb) return ga.localeCompare(gb);
    return (degree.get(nodes[b].id) ?? 0) - (degree.get(nodes[a].id) ?? 0) || a - b;
  });

  const cols = Math.max(1, Math.ceil(Math.sqrt(n)));
  const cellW =
    nodes.reduce((m, nd) => Math.max(m, nd.width), 120) + 64;
  const cellH =
    nodes.reduce(
      (m, nd) => Math.max(m, nd.height + (nd.shape === "circle" ? 28 : 0)),
      56,
    ) + 56;

  const coords = new Array<{ x: number; y: number }>(n);
  order.forEach((nodeIdx, pos) => {
    const col = pos % cols;
    const row = Math.floor(pos / cols);
    coords[nodeIdx] = { x: col * cellW, y: row * cellH };
  });

  return nodes.map((node, i) => ({
    ...node,
    x: coords[i].x,
    y: coords[i].y,
  }));
}

/* ----------------------------------------------------------- orchestrator */

export function computeGraphLayout(params: {
  nodes: unknown;
  edges: unknown;
  layout?: GraphLayoutMode;
  direction?: GraphDirection;
  highlight?: string;
}): GraphLayoutResult {
  const layout = params.layout ?? "layered";
  const direction = params.direction ?? "LR";
  const { nodes, edges, groups } = cleanGraph(params.nodes, params.edges, layout);

  let positioned: PositionedNode[];
  switch (layout) {
    case "force":
      positioned = layoutForce(nodes, edges);
      break;
    case "radial":
      positioned = layoutRadial(nodes, edges, params.highlight);
      break;
    case "grid":
      positioned = layoutGrid(nodes, edges);
      break;
    case "layered":
    default:
      positioned = layoutLayered(nodes, edges, direction);
      break;
  }

  return {
    nodes: positioned,
    edges,
    groups,
    bounds: computeBounds(positioned),
  };
}

/* ---------------------------------------------------------- edge geometry */

/**
 * Computes the boundary intersection point leaving `node` along unit direction (ux, uy),
 * plus optional clearance padding for crisp arrowheads.
 */
export function boundaryPoint(
  node: Pick<PositionedNode, "x" | "y" | "width" | "height" | "radius" | "shape">,
  ux: number,
  uy: number,
  pad = 4,
): { x: number; y: number } {
  const hw = node.width / 2;
  const hh = node.height / 2;

  if (node.shape === "circle") {
    const r = node.radius + pad;
    return { x: node.x + ux * r, y: node.y + uy * r };
  }

  if (node.shape === "diamond") {
    const denom = Math.abs(ux) / (hw + pad) + Math.abs(uy) / (hh + pad);
    const t = denom > 1e-6 ? 1 / denom : 0;
    return { x: node.x + ux * t, y: node.y + uy * t };
  }

  // box / pill (rounded rect approximated cleanly by bounding rectangle)
  const tx = Math.abs(ux) > 1e-6 ? (hw + pad) / Math.abs(ux) : Infinity;
  const ty = Math.abs(uy) > 1e-6 ? (hh + pad) / Math.abs(uy) : Infinity;
  const t = Math.min(tx, ty);
  return { x: node.x + ux * t, y: node.y + uy * t };
}

/**
 * Generates an SVG path `d` and midpoint label coordinates for an edge between two positioned nodes.
 * Supports straight edges, curved parallel/bidirectional separation, and self-loop arcs.
 */
export function computeEdgeGeometry(
  edge: Pick<
    CleanGraphEdge,
    "isSelfLoop" | "hasReverse" | "parallelIndex" | "parallelCount"
  >,
  source: Pick<PositionedNode, "x" | "y" | "width" | "height" | "radius" | "shape">,
  target: Pick<PositionedNode, "x" | "y" | "width" | "height" | "radius" | "shape">,
  directed = true,
): EdgeGeometry {
  if (edge.isSelfLoop) {
    const loopW = Math.max(30, source.width * 0.34);
    const loopH = Math.max(34, source.height * 0.72);
    const startX = source.x + source.width * 0.22;
    const startY = source.y - source.height / 2 - 2;
    const endX = source.x - source.width * 0.22;
    const endY = source.y - source.height / 2 - 4;
    const c1x = startX + loopW;
    const c1y = startY - loopH;
    const c2x = endX - loopW;
    const c2y = endY - loopH;
    return {
      d: `M ${startX.toFixed(1)} ${startY.toFixed(1)} C ${c1x.toFixed(1)} ${c1y.toFixed(1)}, ${c2x.toFixed(1)} ${c2y.toFixed(1)}, ${endX.toFixed(1)} ${endY.toFixed(1)}`,
      labelX: source.x,
      labelY: startY - loopH * 0.78,
    };
  }

  const vx = target.x - source.x;
  const vy = target.y - source.y;
  const dist = Math.hypot(vx, vy);
  if (dist < 1e-3) {
    return {
      d: `M ${source.x.toFixed(1)} ${source.y.toFixed(1)} L ${target.x.toFixed(1)} ${target.y.toFixed(1)}`,
      labelX: source.x,
      labelY: source.y,
    };
  }

  const ux = vx / dist;
  const uy = vy / dist;
  const nx = -uy;
  const ny = ux;

  // Offset curve perpendicularly when multiple edges share endpoints or opposite edges exist.
  let curveOffset = 0;
  if (edge.parallelCount > 1) {
    const centered = edge.parallelIndex - (edge.parallelCount - 1) / 2;
    // Use canonical normal direction so two opposite edges bend to opposite sides.
    const sign =
      source.x < target.x || (source.x === target.x && source.y < target.y)
        ? 1
        : -1;
    curveOffset = centered * 38 * sign;
    if (Math.abs(curveOffset) < 10 && edge.hasReverse) {
      curveOffset = 26;
    }
  } else if (edge.hasReverse) {
    curveOffset = 26;
  }

  const targetPad = directed ? 7 : 3;
  const sourcePad = 3;

  if (Math.abs(curveOffset) < 1) {
    const p1 = boundaryPoint(source, ux, uy, sourcePad);
    const p2 = boundaryPoint(target, -ux, -uy, targetPad);
    return {
      d: `M ${p1.x.toFixed(1)} ${p1.y.toFixed(1)} L ${p2.x.toFixed(1)} ${p2.y.toFixed(1)}`,
      labelX: (p1.x + p2.x) / 2,
      labelY: (p1.y + p2.y) / 2 - 8,
    };
  }

  const midX = (source.x + target.x) / 2 + nx * curveOffset;
  const midY = (source.y + target.y) / 2 + ny * curveOffset;

  const sDx = midX - source.x;
  const sDy = midY - source.y;
  const sLen = Math.hypot(sDx, sDy) || 1;
  const p1 = boundaryPoint(source, sDx / sLen, sDy / sLen, sourcePad);

  const tDx = midX - target.x;
  const tDy = midY - target.y;
  const tLen = Math.hypot(tDx, tDy) || 1;
  const p2 = boundaryPoint(target, tDx / tLen, tDy / tLen, targetPad);

  // Midpoint on quadratic Bézier at t = 0.5
  const labelX = 0.25 * p1.x + 0.5 * midX + 0.25 * p2.x;
  const labelY = 0.25 * p1.y + 0.5 * midY + 0.25 * p2.y;

  return {
    d: `M ${p1.x.toFixed(1)} ${p1.y.toFixed(1)} Q ${midX.toFixed(1)} ${midY.toFixed(1)} ${p2.x.toFixed(1)} ${p2.y.toFixed(1)}`,
    labelX,
    labelY,
  };
}
