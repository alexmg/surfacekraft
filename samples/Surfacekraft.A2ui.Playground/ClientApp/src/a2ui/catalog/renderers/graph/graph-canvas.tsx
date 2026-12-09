"use client";

import "./graph.css";
import {
  useCallback,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
} from "react";
import type { PointerEvent as ReactPointerEvent, WheelEvent } from "react";
import {
  ArrowLeft,
  ArrowRight,
  Maximize2,
  Minus,
  Network,
  Plus,
  RotateCcw,
  X,
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";
import { paletteAt, shortLabel } from "../chart-kit";
import { computeEdgeGeometry, computeGraphLayout } from "./layout";
import type {
  CleanGraphEdge,
  GraphDirection,
  GraphEdgeStyle,
  GraphLayoutMode,
  GraphTone,
  PositionedNode,
} from "./layout";

export interface GraphCanvasProps {
  title?: string;
  subtitle?: string;
  nodes: unknown;
  edges: unknown;
  layout?: GraphLayoutMode;
  direction?: GraphDirection;
  directed?: boolean;
  interactive?: boolean;
  highlight?: string;
  selectedNode?: string;
  onSelectNode?: (nodeId: string | null) => void;
  actionLabel?: string;
  onAction?: () => void;
  height?: number;
}

const LAYOUT_OPTIONS: Array<{ value: GraphLayoutMode; label: string }> = [
  { value: "layered", label: "Layered" },
  { value: "force", label: "Force" },
  { value: "radial", label: "Radial" },
  { value: "grid", label: "Grid" },
];

const TONE_COLOR: Record<GraphTone, string> = {
  default: "var(--a2-graph-node-stroke)",
  positive: "var(--a2-positive, #10b981)",
  negative: "var(--a2-negative, #ef4444)",
  warning: "var(--a2-warning, #f59e0b)",
  info: "var(--a2-info, #0284c7)",
  accent: "var(--a2-accent, #6366f1)",
};

const EDGE_DASH: Record<GraphEdgeStyle, string | undefined> = {
  solid: undefined,
  dashed: "6 4",
  dotted: "2 4",
};

const clamp = (v: number, lo: number, hi: number) =>
  Math.min(Math.max(v, lo), hi);

function GraphSkeleton({ label }: { label: string }) {
  return (
    <div className="a2-graph-stage relative flex h-full w-full flex-col items-center justify-center gap-2 text-muted-foreground">
      <div className="a2-shimmer absolute inset-0 opacity-40" />
      <span className="relative flex size-8 items-center justify-center rounded-full border border-(--a2-line) bg-(--a2-surface)">
        <Network className="size-4 animate-pulse text-(--a2-accent)" />
      </span>
      <span className="relative text-[11.5px]">{label}</span>
    </div>
  );
}

export function GraphCanvas({
  title,
  subtitle,
  nodes: rawNodes,
  edges: rawEdges,
  layout: propLayout,
  direction = "LR",
  directed = true,
  interactive = true,
  highlight,
  selectedNode: controlledSelected,
  onSelectNode,
  actionLabel,
  onAction,
  height = 360,
}: GraphCanvasProps) {
  const uid = useId().replace(/[^a-zA-Z0-9_-]/g, "");
  const initialLayout: GraphLayoutMode = propLayout ?? "layered";
  const [layoutMode, setLayoutMode] = useState<GraphLayoutMode>(initialLayout);

  useEffect(() => {
    if (propLayout) setLayoutMode(propLayout);
  }, [propLayout]);

  const result = useMemo(
    () =>
      computeGraphLayout({
        nodes: rawNodes,
        edges: rawEdges,
        layout: layoutMode,
        direction,
        highlight,
      }),
    [rawNodes, rawEdges, layoutMode, direction, highlight],
  );

  const [dragOffsets, setDragOffsets] = useState<
    Record<string, { dx: number; dy: number }>
  >({});

  // Reset manual drag offsets when the layout mode or direction changes.
  useEffect(() => {
    setDragOffsets({});
  }, [layoutMode, direction]);

  const [internalSelected, setInternalSelected] = useState<string | null>(
    controlledSelected ?? highlight ?? null,
  );

  useEffect(() => {
    if (controlledSelected !== undefined) {
      setInternalSelected(controlledSelected || null);
    }
  }, [controlledSelected]);

  useEffect(() => {
    if (controlledSelected === undefined && highlight !== undefined) {
      setInternalSelected(highlight || null);
    }
  }, [highlight, controlledSelected]);

  const [hoveredId, setHoveredId] = useState<string | null>(null);
  const [activeGroup, setActiveGroup] = useState<string | null>(null);

  const validNodeIds = useMemo(
    () => new Set(result.nodes.map((n) => n.id)),
    [result.nodes],
  );

  const selectedId =
    internalSelected && validNodeIds.has(internalSelected)
      ? internalSelected
      : null;

  const selectNode = useCallback(
    (next: string | null) => {
      setInternalSelected(next);
      onSelectNode?.(next);
    },
    [onSelectNode],
  );

  const positionedNodes = useMemo<PositionedNode[]>(
    () =>
      result.nodes.map((n) => {
        const off = dragOffsets[n.id];
        return off ? { ...n, x: n.x + off.dx, y: n.y + off.dy } : n;
      }),
    [result.nodes, dragOffsets],
  );

  const nodeMap = useMemo(() => {
    const map = new Map<string, PositionedNode>();
    for (const n of positionedNodes) map.set(n.id, n);
    return map;
  }, [positionedNodes]);

  const groupIndex = useMemo(() => {
    const map = new Map<string, number>();
    result.groups.forEach((g, i) => map.set(g, i));
    return map;
  }, [result.groups]);

  const nodeColor = useCallback(
    (node: PositionedNode): string => {
      if (node.tone && node.tone !== "default") return TONE_COLOR[node.tone];
      if (node.group !== undefined) {
        const gi = groupIndex.get(node.group);
        if (gi !== undefined) return paletteAt(gi);
      }
      return "var(--ts-chart-1)";
    },
    [groupIndex],
  );

  // Viewport measurement + pan/zoom camera state.
  const stageRef = useRef<HTMLDivElement | null>(null);
  const [stageSize, setStageSize] = useState<{ w: number; h: number }>({
    w: 640,
    h: height,
  });

  useEffect(() => {
    const el = stageRef.current;
    if (!el || typeof ResizeObserver === "undefined") return;
    const update = () => {
      const rect = el.getBoundingClientRect();
      if (rect.width > 0 && rect.height > 0) {
        setStageSize({ w: rect.width, h: rect.height });
      }
    };
    update();
    const obs = new ResizeObserver(update);
    obs.observe(el);
    return () => obs.disconnect();
  }, []);

  const computeFitTransform = useCallback(
    (w: number, h: number) => {
      const b = result.bounds;
      const pad = 28;
      const availW = Math.max(80, w - pad * 2);
      const availH = Math.max(80, h - pad * 2);
      const scale = clamp(
        Math.min(availW / b.width, availH / b.height),
        0.35,
        1.35,
      );
      const cx = (b.minX + b.maxX) / 2;
      const cy = (b.minY + b.maxY) / 2;
      return {
        tx: w / 2 - cx * scale,
        ty: h / 2 - cy * scale,
        k: scale,
      };
    },
    [result.bounds],
  );

  const [camera, setCamera] = useState<{ tx: number; ty: number; k: number }>(
    () => computeFitTransform(640, height),
  );
  const userPannedRef = useRef(false);

  const fitView = useCallback(() => {
    userPannedRef.current = false;
    setCamera(computeFitTransform(stageSize.w, stageSize.h));
  }, [computeFitTransform, stageSize.w, stageSize.h]);

  useEffect(() => {
    if (!userPannedRef.current) {
      setCamera(computeFitTransform(stageSize.w, stageSize.h));
    }
  }, [computeFitTransform, stageSize.w, stageSize.h]);

  // Refit whenever the layout mode changes.
  useEffect(() => {
    userPannedRef.current = false;
    setCamera(computeFitTransform(stageSize.w, stageSize.h));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [layoutMode, direction]);

  // Spotlight logic (hover takes transient precedence over click selection; group filter works independently).
  const focusId = hoveredId ?? selectedId;
  const focusNeighbors = useMemo(() => {
    if (!focusId) return null;
    const set = new Set<string>([focusId]);
    for (const e of result.edges) {
      if (e.source === focusId) set.add(e.target);
      if (e.target === focusId) set.add(e.source);
    }
    return set;
  }, [focusId, result.edges]);

  const isNodeHighlighted = useCallback(
    (node: PositionedNode): boolean => {
      if (focusNeighbors) return focusNeighbors.has(node.id);
      if (activeGroup) return node.group === activeGroup;
      return true;
    },
    [focusNeighbors, activeGroup],
  );

  const isEdgeHighlighted = useCallback(
    (edge: CleanGraphEdge): boolean => {
      if (focusId) return edge.source === focusId || edge.target === focusId;
      if (activeGroup) {
        const s = nodeMap.get(edge.source);
        const t = nodeMap.get(edge.target);
        return s?.group === activeGroup || t?.group === activeGroup;
      }
      return true;
    },
    [focusId, activeGroup, nodeMap],
  );

  // Pointer interaction state (canvas pan vs individual node drag).
  const dragStateRef = useRef<
    | {
        kind: "pan";
        pointerId: number;
        startX: number;
        startY: number;
        origTx: number;
        origTy: number;
        moved: boolean;
      }
    | {
        kind: "node";
        pointerId: number;
        nodeId: string;
        startX: number;
        startY: number;
        origDx: number;
        origDy: number;
        moved: boolean;
      }
    | null
  >(null);

  const onStagePointerDown = (e: ReactPointerEvent<SVGSVGElement>) => {
    if (!interactive || e.button !== 0) return;
    if ((e.target as Element)?.closest?.("[data-graph-node]")) return;
    e.currentTarget.setPointerCapture(e.pointerId);
    dragStateRef.current = {
      kind: "pan",
      pointerId: e.pointerId,
      startX: e.clientX,
      startY: e.clientY,
      origTx: camera.tx,
      origTy: camera.ty,
      moved: false,
    };
  };

  const onNodePointerDown = (
    nodeId: string,
    e: ReactPointerEvent<SVGGElement>,
  ) => {
    if (!interactive || e.button !== 0) return;
    e.stopPropagation();
    const svg = e.currentTarget.ownerSVGElement;
    svg?.setPointerCapture(e.pointerId);
    const existing = dragOffsets[nodeId] ?? { dx: 0, dy: 0 };
    dragStateRef.current = {
      kind: "node",
      pointerId: e.pointerId,
      nodeId,
      startX: e.clientX,
      startY: e.clientY,
      origDx: existing.dx,
      origDy: existing.dy,
      moved: false,
    };
  };

  const onStagePointerMove = (e: ReactPointerEvent<SVGSVGElement>) => {
    const st = dragStateRef.current;
    if (!st || st.pointerId !== e.pointerId) return;
    const dxScreen = e.clientX - st.startX;
    const dyScreen = e.clientY - st.startY;
    if (!st.moved && Math.hypot(dxScreen, dyScreen) >= 4) {
      st.moved = true;
    }
    if (!st.moved) return;

    if (st.kind === "pan") {
      userPannedRef.current = true;
      setCamera((c) => ({
        ...c,
        tx: st.origTx + dxScreen,
        ty: st.origTy + dyScreen,
      }));
    } else {
      const nextDx = st.origDx + dxScreen / camera.k;
      const nextDy = st.origDy + dyScreen / camera.k;
      setDragOffsets((prev) => ({
        ...prev,
        [st.nodeId]: { dx: nextDx, dy: nextDy },
      }));
    }
  };

  const onStagePointerUp = (e: ReactPointerEvent<SVGSVGElement>) => {
    const st = dragStateRef.current;
    if (!st || st.pointerId !== e.pointerId) return;
    dragStateRef.current = null;
    if (e.currentTarget.hasPointerCapture(e.pointerId)) {
      e.currentTarget.releasePointerCapture(e.pointerId);
    }
    if (!st.moved) {
      if (st.kind === "node") {
        selectNode(selectedId === st.nodeId ? null : st.nodeId);
      } else if (selectedId) {
        selectNode(null);
      }
    }
  };

  const zoomBy = useCallback(
    (factor: number, anchorX?: number, anchorY?: number) => {
      userPannedRef.current = true;
      setCamera((c) => {
        const nextK = clamp(c.k * factor, 0.25, 3);
        const ax = anchorX ?? stageSize.w / 2;
        const ay = anchorY ?? stageSize.h / 2;
        const ratio = nextK / c.k;
        return {
          k: nextK,
          tx: ax - (ax - c.tx) * ratio,
          ty: ay - (ay - c.ty) * ratio,
        };
      });
    },
    [stageSize.w, stageSize.h],
  );

  const onStageWheel = (e: WheelEvent<SVGSVGElement>) => {
    if (!interactive || !(e.ctrlKey || e.metaKey)) return;
    e.preventDefault();
    const rect = e.currentTarget.getBoundingClientRect();
    const factor = e.deltaY < 0 ? 1.14 : 1 / 1.14;
    zoomBy(factor, e.clientX - rect.left, e.clientY - rect.top);
  };

  // Weight range for proportional edge stroke widths.
  const edgeWeightRange = useMemo(() => {
    let min = Infinity;
    let max = -Infinity;
    for (const e of result.edges) {
      if (e.weight < min) min = e.weight;
      if (e.weight > max) max = e.weight;
    }
    return { min, max, spread: Number.isFinite(min) && max > min };
  }, [result.edges]);

  const edgeStrokeWidth = (e: CleanGraphEdge, highlighted: boolean) => {
    const base = edgeWeightRange.spread
      ? 1.3 +
        ((e.weight - edgeWeightRange.min) /
          (edgeWeightRange.max - edgeWeightRange.min)) *
          2.2
      : 1.5;
    return highlighted && focusId ? base + 0.65 : base;
  };

  // Selected node details for inspector bar.
  const selectedDetails = useMemo(() => {
    if (!selectedId) return null;
    const node = nodeMap.get(selectedId);
    if (!node) return null;
    const incoming: Array<{ id: string; label: string; edgeLabel?: string }> =
      [];
    const outgoing: Array<{ id: string; label: string; edgeLabel?: string }> =
      [];
    for (const e of result.edges) {
      if (e.target === selectedId) {
        const src = nodeMap.get(e.source);
        if (src)
          incoming.push({ id: src.id, label: src.label, edgeLabel: e.label });
      }
      if (e.source === selectedId) {
        const tgt = nodeMap.get(e.target);
        if (tgt)
          outgoing.push({ id: tgt.id, label: tgt.label, edgeLabel: e.label });
      }
    }
    return { node, incoming, outgoing };
  }, [selectedId, nodeMap, result.edges]);

  const hasDragged = Object.keys(dragOffsets).length > 0;
  const clampedHeight = clamp(height, 220, 680);

  // Build marker color keys used in this graph.
  const markerColors: Array<{ key: string; color: string }> = [
    { key: "default", color: "var(--a2-graph-edge)" },
    { key: "active", color: "var(--a2-graph-edge-active)" },
    { key: "positive", color: TONE_COLOR.positive },
    { key: "negative", color: TONE_COLOR.negative },
    { key: "warning", color: TONE_COLOR.warning },
    { key: "info", color: TONE_COLOR.info },
    { key: "accent", color: TONE_COLOR.accent },
  ];

  return (
    <div className="a2-card a2-enter flex w-full min-w-0 flex-col overflow-hidden">
      {/* Header */}
      <div className="flex min-w-0 flex-wrap items-center justify-between gap-2.5 px-4 py-3">
        <div className="flex min-w-0 items-center gap-2.5">
          <span className="flex size-6 shrink-0 items-center justify-center rounded-md bg-(--a2-accent)/15 text-(--a2-accent)">
            <Network className="size-3.5" />
          </span>
          <div className="min-w-0">
            <div className="truncate text-[14px] font-semibold tracking-tight text-foreground">
              {title ?? "Graph"}
            </div>
            {subtitle ? (
              <div className="truncate text-[12px] text-muted-foreground">
                {subtitle}
              </div>
            ) : null}
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-1.5">
          <Badge
            variant="outline"
            className="h-5 px-2 text-[11px] font-normal tabular-nums text-muted-foreground"
          >
            {result.nodes.length} {result.nodes.length === 1 ? "node" : "nodes"}
            {" · "}
            {result.edges.length} {result.edges.length === 1 ? "edge" : "edges"}
          </Badge>

          {interactive && result.nodes.length > 0 ? (
            <div
              role="group"
              aria-label="Graph layout"
              className="inline-flex items-center rounded-md border border-(--a2-line) bg-black/[0.02] p-0.5 dark:bg-white/[0.025]"
            >
              {LAYOUT_OPTIONS.map((opt) => (
                <button
                  key={opt.value}
                  type="button"
                  onClick={() => setLayoutMode(opt.value)}
                  className={cn(
                    "rounded-[4px] px-2 py-0.5 text-[11px] font-medium transition-colors",
                    layoutMode === opt.value
                      ? "bg-(--a2-surface) text-foreground shadow-xs"
                      : "text-muted-foreground hover:text-foreground",
                  )}
                >
                  {opt.label}
                </button>
              ))}
            </div>
          ) : null}
        </div>
      </div>

      {/* Group Legend */}
      {result.groups.length > 1 ? (
        <div className="flex flex-wrap items-center gap-1.5 border-t border-(--a2-line) px-4 py-2">
          {result.groups.map((group, idx) => {
            const isActive = activeGroup === group;
            return (
              <button
                key={group}
                type="button"
                onClick={() => setActiveGroup(isActive ? null : group)}
                className={cn(
                  "inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-[11.5px] transition-colors",
                  isActive
                    ? "border-(--a2-accent)/50 bg-(--a2-accent)/12 font-medium text-foreground"
                    : "border-(--a2-line) bg-black/[0.015] text-muted-foreground hover:text-foreground dark:bg-white/[0.02]",
                )}
              >
                <span
                  className="size-2 shrink-0 rounded-full"
                  style={{ backgroundColor: paletteAt(idx) }}
                />
                <span>{group}</span>
              </button>
            );
          })}
          {activeGroup ? (
            <button
              type="button"
              onClick={() => setActiveGroup(null)}
              className="ml-1 text-[11px] text-muted-foreground underline-offset-2 hover:text-foreground hover:underline"
            >
              Clear filter
            </button>
          ) : null}
        </div>
      ) : null}

      {/* Interactive SVG Stage */}
      <div
        ref={stageRef}
        className="relative w-full min-w-0 overflow-hidden border-t border-(--a2-line)"
        style={{ height: clampedHeight }}
      >
        {result.nodes.length === 0 ? (
          <GraphSkeleton label="Waiting for graph nodes" />
        ) : (
          <>
            <svg
              role="img"
              aria-label={
                title
                  ? `${title}: graph with ${result.nodes.length} nodes and ${result.edges.length} edges`
                  : `Graph with ${result.nodes.length} nodes and ${result.edges.length} edges`
              }
              className={cn(
                "a2-graph-stage block h-full w-full",
                interactive ? "cursor-grab active:cursor-grabbing" : "",
              )}
              onPointerDown={onStagePointerDown}
              onPointerMove={onStagePointerMove}
              onPointerUp={onStagePointerUp}
              onPointerCancel={onStagePointerUp}
              onWheel={onStageWheel}
            >
              <defs>
                {markerColors.map(({ key, color }) => (
                  <marker
                    key={key}
                    id={`${uid}-arrow-${key}`}
                    viewBox="0 0 10 10"
                    refX="8.5"
                    refY="5"
                    markerWidth="6.5"
                    markerHeight="6.5"
                    orient="auto-start-reverse"
                  >
                    <path d="M 1 1.5 L 8.5 5 L 1 8.5 z" fill={color} />
                  </marker>
                ))}
              </defs>

              <g
                transform={`translate(${camera.tx.toFixed(1)}, ${camera.ty.toFixed(1)}) scale(${camera.k.toFixed(4)})`}
              >
                {/* Edges */}
                <g>
                  {result.edges.map((edge) => {
                    const src = nodeMap.get(edge.source);
                    const tgt = nodeMap.get(edge.target);
                    if (!src || !tgt) return null;
                    const geom = computeEdgeGeometry(edge, src, tgt, directed);
                    const highlighted = isEdgeHighlighted(edge);
                    const dimmed = Boolean(focusId || activeGroup) && !highlighted;
                    const toneKey =
                      edge.tone && edge.tone !== "default"
                        ? edge.tone
                        : highlighted && focusId
                          ? "active"
                          : "default";
                    const strokeColor =
                      toneKey === "active"
                        ? "var(--a2-graph-edge-active)"
                        : toneKey === "default"
                          ? "var(--a2-graph-edge)"
                          : TONE_COLOR[toneKey as GraphTone];
                    const markerEnd = directed
                      ? `url(#${uid}-arrow-${toneKey})`
                      : undefined;
                    const markerStart =
                      directed && edge.bidirectional
                        ? `url(#${uid}-arrow-${toneKey})`
                        : undefined;

                    return (
                      <g
                        key={edge.id}
                        className="a2-graph-edge"
                        data-dimmed={dimmed ? "true" : undefined}
                      >
                        <path
                          d={geom.d}
                          fill="none"
                          stroke={strokeColor}
                          strokeWidth={edgeStrokeWidth(edge, highlighted)}
                          strokeDasharray={EDGE_DASH[edge.style]}
                          strokeLinecap="round"
                          markerEnd={markerEnd}
                          markerStart={markerStart}
                        />
                        {edge.label ? (
                          <g
                            transform={`translate(${geom.labelX.toFixed(1)}, ${geom.labelY.toFixed(1)})`}
                            pointerEvents="none"
                          >
                            <rect
                              x={-(Math.min(edge.label.length, 20) * 3.4 + 6)}
                              y={-9}
                              width={Math.min(edge.label.length, 20) * 6.8 + 12}
                              height={18}
                              rx={5}
                              fill="var(--a2-graph-edge-label-bg)"
                              stroke="var(--a2-graph-edge-label-border)"
                              strokeWidth={1}
                            />
                            <text
                              textAnchor="middle"
                              dominantBaseline="central"
                              fill="var(--a2-graph-node-muted)"
                              fontSize={10.5}
                              fontWeight={500}
                            >
                              {shortLabel(edge.label, 20)}
                            </text>
                          </g>
                        ) : null}
                      </g>
                    );
                  })}
                </g>

                {/* Nodes */}
                <g>
                  {positionedNodes.map((node) => {
                    const accent = nodeColor(node);
                    const isSelected = selectedId === node.id;
                    const isHovered = hoveredId === node.id;
                    const highlighted = isNodeHighlighted(node);
                    const dimmed = Boolean(focusId || activeGroup) && !highlighted;
                    const hw = node.width / 2;
                    const hh = node.height / 2;

                    return (
                      <g
                        key={node.id}
                        data-graph-node={node.id}
                        data-selected={isSelected ? "true" : undefined}
                        data-hovered={isHovered ? "true" : undefined}
                        data-dimmed={dimmed ? "true" : undefined}
                        className="a2-graph-node"
                        role={interactive ? "button" : undefined}
                        tabIndex={interactive ? 0 : undefined}
                        aria-label={`${node.label}${node.subtitle ? `, ${node.subtitle}` : ""}${node.group ? `, group ${node.group}` : ""}`}
                        aria-pressed={interactive ? isSelected : undefined}
                        transform={`translate(${node.x.toFixed(1)}, ${node.y.toFixed(1)})`}
                        onPointerDown={(e) => onNodePointerDown(node.id, e)}
                        onPointerEnter={() => interactive && setHoveredId(node.id)}
                        onPointerLeave={() =>
                          interactive &&
                          setHoveredId((cur) => (cur === node.id ? null : cur))
                        }
                        onKeyDown={(e) => {
                          if (!interactive) return;
                          if (e.key === "Enter" || e.key === " ") {
                            e.preventDefault();
                            selectNode(selectedId === node.id ? null : node.id);
                          } else if (e.key === "Escape") {
                            selectNode(null);
                          }
                        }}
                      >
                        {/* Shape geometry + selection ring */}
                        {node.shape === "circle" ? (
                          <>
                            <circle
                              className="a2-graph-node-ring"
                              r={node.radius + 5}
                              fill="none"
                              stroke={accent}
                              strokeWidth={2}
                              opacity={isSelected || isHovered ? 0.55 : 0}
                            />
                            <circle
                              r={node.radius}
                              fill="var(--a2-graph-node-fill)"
                              stroke={isSelected || isHovered ? accent : accent}
                              strokeWidth={isSelected ? 2.5 : 1.75}
                            />
                            <circle
                              r={node.radius - 4}
                              fill={accent}
                              opacity={0.14}
                            />
                            <text
                              y={node.radius + 14}
                              textAnchor="middle"
                              fill="var(--a2-graph-node-fg)"
                              fontSize={12}
                              fontWeight={600}
                            >
                              {shortLabel(node.label, 20)}
                            </text>
                            {node.subtitle ? (
                              <text
                                y={node.radius + 27}
                                textAnchor="middle"
                                fill="var(--a2-graph-node-muted)"
                                fontSize={10.5}
                              >
                                {shortLabel(node.subtitle, 22)}
                              </text>
                            ) : null}
                            <text
                              textAnchor="middle"
                              dominantBaseline="central"
                              fill={accent}
                              fontSize={11.5}
                              fontWeight={700}
                            >
                              {node.label.slice(0, 2).toUpperCase()}
                            </text>
                          </>
                        ) : node.shape === "diamond" ? (
                          <>
                            <polygon
                              className="a2-graph-node-ring"
                              points={`0,${-(hh + 5)} ${hw + 5},0 0,${hh + 5} ${-(hw + 5)},0`}
                              fill="none"
                              stroke={accent}
                              strokeWidth={2}
                              opacity={isSelected || isHovered ? 0.5 : 0}
                            />
                            <polygon
                              points={`0,${-hh} ${hw},0 0,${hh} ${-hw},0`}
                              fill="var(--a2-graph-node-fill)"
                              stroke={
                                isSelected || isHovered
                                  ? accent
                                  : "var(--a2-graph-node-stroke)"
                              }
                              strokeWidth={isSelected ? 2.2 : 1.4}
                            />
                            <polygon
                              points={`0,${-(hh - 3)} ${hw - 4},0 0,${hh - 3} ${-(hw - 4)},0`}
                              fill={accent}
                              opacity={0.1}
                            />
                            <text
                              y={node.subtitle ? -5 : 0}
                              textAnchor="middle"
                              dominantBaseline="central"
                              fill="var(--a2-graph-node-fg)"
                              fontSize={12}
                              fontWeight={600}
                            >
                              {shortLabel(node.label, 18)}
                            </text>
                            {node.subtitle ? (
                              <text
                                y={11}
                                textAnchor="middle"
                                dominantBaseline="central"
                                fill="var(--a2-graph-node-muted)"
                                fontSize={10}
                              >
                                {shortLabel(node.subtitle, 20)}
                              </text>
                            ) : null}
                          </>
                        ) : (
                          <>
                            <rect
                              className="a2-graph-node-ring"
                              x={-(hw + 4)}
                              y={-(hh + 4)}
                              width={node.width + 8}
                              height={node.height + 8}
                              rx={node.shape === "pill" ? (node.height + 8) / 2 : 11}
                              fill="none"
                              stroke={accent}
                              strokeWidth={2}
                              opacity={isSelected || isHovered ? 0.5 : 0}
                            />
                            <rect
                              x={-hw}
                              y={-hh}
                              width={node.width}
                              height={node.height}
                              rx={node.shape === "pill" ? hh : 8}
                              fill="var(--a2-graph-node-fill)"
                              stroke={
                                isSelected || isHovered
                                  ? accent
                                  : "var(--a2-graph-node-stroke)"
                              }
                              strokeWidth={isSelected ? 2.2 : 1.3}
                            />
                            {/* Color accent dot */}
                            <circle
                              cx={-hw + 14}
                              cy={0}
                              r={4}
                              fill={accent}
                            />
                            <text
                              x={6}
                              y={node.subtitle ? -7 : 0}
                              textAnchor="middle"
                              dominantBaseline="central"
                              fill="var(--a2-graph-node-fg)"
                              fontSize={12}
                              fontWeight={600}
                            >
                              {shortLabel(node.label, 22)}
                            </text>
                            {node.subtitle ? (
                              <text
                                x={6}
                                y={10}
                                textAnchor="middle"
                                dominantBaseline="central"
                                fill="var(--a2-graph-node-muted)"
                                fontSize={10.5}
                              >
                                {shortLabel(node.subtitle, 24)}
                              </text>
                            ) : null}
                          </>
                        )}
                      </g>
                    );
                  })}
                </g>
              </g>
            </svg>

            {/* Floating Zoom / Fit / Reset Controls */}
            {interactive ? (
              <div className="absolute bottom-2.5 right-2.5 flex items-center gap-1 rounded-lg border border-(--a2-line) bg-(--a2-surface)/92 p-1 shadow-sm backdrop-blur-xs">
                <button
                  type="button"
                  onClick={() => zoomBy(1.2)}
                  aria-label="Zoom in"
                  title="Zoom in"
                  className="grid size-6 place-items-center rounded text-muted-foreground transition-colors hover:bg-black/[0.06] hover:text-foreground dark:hover:bg-white/[0.08]"
                >
                  <Plus className="size-3.5" />
                </button>
                <button
                  type="button"
                  onClick={() => zoomBy(1 / 1.2)}
                  aria-label="Zoom out"
                  title="Zoom out"
                  className="grid size-6 place-items-center rounded text-muted-foreground transition-colors hover:bg-black/[0.06] hover:text-foreground dark:hover:bg-white/[0.08]"
                >
                  <Minus className="size-3.5" />
                </button>
                <button
                  type="button"
                  onClick={fitView}
                  aria-label="Fit graph to view"
                  title="Fit to view"
                  className="grid size-6 place-items-center rounded text-muted-foreground transition-colors hover:bg-black/[0.06] hover:text-foreground dark:hover:bg-white/[0.08]"
                >
                  <Maximize2 className="size-3.5" />
                </button>
                {hasDragged ? (
                  <button
                    type="button"
                    onClick={() => {
                      setDragOffsets({});
                      fitView();
                    }}
                    aria-label="Reset node positions"
                    title="Reset layout"
                    className="grid size-6 place-items-center rounded text-muted-foreground transition-colors hover:bg-black/[0.06] hover:text-foreground dark:hover:bg-white/[0.08]"
                  >
                    <RotateCcw className="size-3.5" />
                  </button>
                ) : null}
              </div>
            ) : null}
          </>
        )}
      </div>

      {/* Selected Node Inspector Strip */}
      {selectedDetails ? (
        <div className="flex flex-wrap items-center justify-between gap-2.5 border-t border-(--a2-line) bg-black/[0.015] px-4 py-2.5 dark:bg-white/[0.02]">
          <div className="flex min-w-0 flex-1 flex-wrap items-center gap-2">
            <span
              className="size-2.5 shrink-0 rounded-full"
              style={{ backgroundColor: nodeColor(selectedDetails.node) }}
            />
            <span className="truncate text-[13px] font-semibold text-foreground">
              {selectedDetails.node.label}
            </span>
            {selectedDetails.node.subtitle ? (
              <span className="truncate text-[12px] text-muted-foreground">
                {selectedDetails.node.subtitle}
              </span>
            ) : null}
            {selectedDetails.node.group ? (
              <Badge variant="outline" className="h-5 px-2 text-[10.5px]">
                {selectedDetails.node.group}
              </Badge>
            ) : null}
            <span className="text-[11px] tabular-nums text-muted-foreground">
              {selectedDetails.incoming.length} in ·{" "}
              {selectedDetails.outgoing.length} out
            </span>

            {selectedDetails.incoming.length > 0 ||
            selectedDetails.outgoing.length > 0 ? (
              <div className="flex flex-wrap items-center gap-1">
                {selectedDetails.incoming.slice(0, 3).map((nb, i) => (
                  <button
                    key={`in-${nb.id}-${i}`}
                    type="button"
                    onClick={() => selectNode(nb.id)}
                    className="inline-flex items-center gap-1 rounded-md border border-(--a2-line) bg-(--a2-surface) px-1.5 py-0.5 text-[11px] text-muted-foreground transition-colors hover:border-(--a2-accent)/50 hover:text-foreground"
                  >
                    <ArrowLeft className="size-2.5" />
                    <span className="max-w-[110px] truncate">{nb.label}</span>
                  </button>
                ))}
                {selectedDetails.outgoing.slice(0, 3).map((nb, i) => (
                  <button
                    key={`out-${nb.id}-${i}`}
                    type="button"
                    onClick={() => selectNode(nb.id)}
                    className="inline-flex items-center gap-1 rounded-md border border-(--a2-line) bg-(--a2-surface) px-1.5 py-0.5 text-[11px] text-muted-foreground transition-colors hover:border-(--a2-accent)/50 hover:text-foreground"
                  >
                    <span className="max-w-[110px] truncate">{nb.label}</span>
                    <ArrowRight className="size-2.5" />
                  </button>
                ))}
              </div>
            ) : null}
          </div>

          <div className="flex shrink-0 items-center gap-1.5">
            {onAction ? (
              <Button size="xs" variant="secondary" onClick={onAction}>
                {actionLabel ?? "Inspect"}
              </Button>
            ) : null}
            <button
              type="button"
              onClick={() => selectNode(null)}
              aria-label="Clear selection"
              className="grid size-6 place-items-center rounded text-muted-foreground transition-colors hover:bg-black/[0.06] hover:text-foreground dark:hover:bg-white/[0.08]"
            >
              <X className="size-3.5" />
            </button>
          </div>
        </div>
      ) : null}
    </div>
  );
}
