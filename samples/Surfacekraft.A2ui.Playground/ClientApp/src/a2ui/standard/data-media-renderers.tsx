"use client";

import dynamic from "next/dynamic";
import { createContext, useContext, useMemo, useState } from "react";
import type { CSSProperties, ReactNode, SVGAttributes } from "react";
import {
  areaY,
  barX,
  barY,
  defineChart,
  group,
  lineY,
  stack,
} from "@tanstack/charts";
import { pie, polar, radialArc } from "@tanstack/charts/polar";
import { scaleBand } from "@tanstack/charts/scales/band";
import { scaleLinear } from "@tanstack/charts/scales/linear";
import { scalePoint } from "@tanstack/charts/scales/point";
import { tooltip } from "@tanstack/charts/tooltip";
import { Chart as TanStackChart } from "@tanstack/react-charts";
import {
  ChevronRight,
  ExternalLink,
  Globe,
  Star,
  X,
} from "lucide-react";
import {
  ChartFrame,
  GRID,
  Plot,
  THEME,
  fmtValue,
  paletteAt,
  shortLabel,
  smoothCurve,
  tickFormatter,
} from "@/a2ui/catalog/renderers/chart-kit";
import type { Row } from "@/a2ui/catalog/renderers/chart-kit";
import { iconFor } from "@/a2ui/catalog/renderers/data";
import { asArray } from "@/a2ui/catalog/renderers/format";
import type { NumberFormat } from "@/a2ui/catalog/renderers/format";
import type { MapPoint } from "@/a2ui/catalog/renderers/map/geo";
import type { MapCanvasProps } from "@/a2ui/catalog/renderers/map/map-canvas";
import { useA2uiAccessibility } from "@/lib/a2ui-engine";
import { cn } from "@/lib/utils";
import {
  num,
  resolveBackground,
  resolveRadius,
  resolveSize,
  resolveSpace,
  resolveTextColor,
  str,
} from "./style-utils";

type P = Record<string, unknown>;

const MapCanvas = dynamic<MapCanvasProps>(
  () => import("@/a2ui/catalog/renderers/map/map-canvas"),
  {
    ssr: false,
    loading: () => (
      <div className="a2-shimmer grid h-full w-full place-items-center text-[12px] text-muted-foreground">
        Loading map...
      </div>
    ),
  },
);

/* ------------------------------------------------------------------- Table */

const TableHeaderContext = createContext(false);

type ColumnSpec = { key?: string; label: string; align?: "start" | "center" | "end" | "left" | "right" };

function normalizeCols(columns: unknown): ColumnSpec[] {
  return asArray<unknown>(columns).map((c, idx) => {
    if (typeof c === "string" || typeof c === "number") {
      return { label: String(c), key: String(c) || String(idx) };
    }
    if (c && typeof c === "object") {
      const o = c as Record<string, unknown>;
      return {
        key: typeof o.key === "string" ? o.key : String(idx),
        label: str(o.label ?? o.title ?? o.key ?? idx),
        align: typeof o.align === "string" ? (o.align as ColumnSpec["align"]) : undefined,
      };
    }
    return { label: "", key: String(idx) };
  });
}

function alignCss(a?: string): CSSProperties["textAlign"] {
  if (a === "end" || a === "right") return "right";
  if (a === "center") return "center";
  return "left";
}

function TableComponent(p: P) {
  const aria = useA2uiAccessibility();
  const cols = normalizeCols(p.columns);
  const rows = asArray<unknown>(p.rows);
  const hasChildren = Boolean(p.children);
  const dividers = p.dividers !== false;

  return (
    <div
      {...aria}
      className="w-full min-w-0 overflow-hidden border"
      style={{
        borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
        borderRadius: "var(--a2ui-radius-lg, 12px)",
        background: "var(--a2ui-color-surface, var(--a2-surface))",
      }}
    >
      {p.caption ? (
        <div
          className="border-b px-4 py-2.5 text-[13px] font-semibold"
          style={{
            borderColor: "var(--a2ui-color-border-subtle, var(--a2-line))",
            color: "var(--a2ui-color-text-default, currentColor)",
          }}
        >
          {str(p.caption)}
        </div>
      ) : null}
      <div className="w-full overflow-x-auto">
        <table
          className={cn(
            "w-full border-collapse text-[13px]",
            p.columnSizing === "fixed" && "table-fixed",
          )}
        >
          {hasChildren ? (
            p.children as ReactNode
          ) : (
            <>
              {cols.length > 0 ? (
                <thead
                  className={cn(Boolean(p.stickyHeader) && "sticky top-0 z-10")}
                  style={{
                    background:
                      "var(--a2ui-color-surface-secondary, var(--a2-well))",
                  }}
                >
                  <tr
                    className={dividers ? "border-b" : undefined}
                    style={{
                      borderColor:
                        "var(--a2ui-color-border-default, var(--a2-line))",
                    }}
                  >
                    {cols.map((c, i) => (
                      <th
                        key={i}
                        className="px-4 py-2.5 text-[11.5px] font-medium"
                        style={{
                          textAlign: alignCss(c.align),
                          color:
                            "var(--a2ui-color-text-secondary, var(--muted-foreground))",
                        }}
                      >
                        {c.label}
                      </th>
                    ))}
                  </tr>
                </thead>
              ) : null}
              <tbody>
                {rows.length === 0 ? (
                  <tr>
                    <td
                      colSpan={Math.max(1, cols.length)}
                      className="px-4 py-6 text-center text-[12.5px]"
                      style={{
                        color:
                          "var(--a2ui-color-text-secondary, var(--muted-foreground))",
                      }}
                    >
                      {str(p.emptyLabel) || "No rows"}
                    </td>
                  </tr>
                ) : (
                  rows.map((r, ri) => {
                    const cells = Array.isArray(r)
                      ? r
                      : r && typeof r === "object"
                        ? Array.isArray((r as Record<string, unknown>).cells)
                          ? ((r as Record<string, unknown>).cells as unknown[])
                          : cols.map((c) =>
                              (r as Record<string, unknown>)[c.key ?? c.label],
                            )
                        : [r];
                    return (
                      <tr
                        key={ri}
                        className={dividers ? "border-b last:border-b-0" : undefined}
                        style={{
                          borderColor:
                            "var(--a2ui-color-border-subtle, var(--a2-line))",
                        }}
                      >
                        {cells.map((cellVal, ci) => (
                          <td
                            key={ci}
                            className="px-4 py-2.5 tabular-nums"
                            style={{
                              textAlign: alignCss(cols[ci]?.align),
                              color:
                                ci === 0
                                  ? "var(--a2ui-color-text-default, currentColor)"
                                  : "var(--a2ui-color-text-prose, currentColor)",
                              fontWeight: ci === 0 ? 500 : undefined,
                            }}
                          >
                            {cellVal == null ? "-" : String(cellVal)}
                          </td>
                        ))}
                      </tr>
                    );
                  })
                )}
              </tbody>
            </>
          )}
        </table>
      </div>
    </div>
  );
}

function TableSectionComponent(p: P) {
  const isHeader = Boolean(p.header);
  const Tag = isHeader ? "thead" : "tbody";
  return (
    <TableHeaderContext.Provider value={isHeader}>
      <Tag
        style={{
          background: isHeader
            ? "var(--a2ui-color-surface-secondary, var(--a2-well))"
            : undefined,
        }}
      >
        {p.children as ReactNode}
      </Tag>
    </TableHeaderContext.Provider>
  );
}

function TableRowComponent(p: P) {
  const inHead = useContext(TableHeaderContext);
  const isHeader = Boolean(p.header) || inHead;
  return (
    <TableHeaderContext.Provider value={isHeader}>
      <tr
        className="border-b last:border-b-0"
        style={{
          borderColor: "var(--a2ui-color-border-subtle, var(--a2-line))",
        }}
      >
        {p.label ? (
          <th
            colSpan={num(p.labelColSpan)}
            className="px-4 py-2.5 text-left font-medium"
          >
            {str(p.label)}
          </th>
        ) : null}
        {p.children as ReactNode}
      </tr>
    </TableHeaderContext.Provider>
  );
}

function TableCellComponent(p: P) {
  const inHead = useContext(TableHeaderContext);
  const isHeader = Boolean(p.header) || inHead;
  const Tag = isHeader ? "th" : "td";
  return (
    <Tag
      colSpan={num(p.colSpan)}
      rowSpan={num(p.rowSpan)}
      className={cn(
        "px-4 py-2.5 tabular-nums",
        isHeader && "text-[11.5px] font-medium",
      )}
      style={{
        textAlign: alignCss(typeof p.align === "string" ? p.align : undefined),
        verticalAlign: typeof p.vAlign === "string" ? p.vAlign : undefined,
        width: resolveSize(p.width),
        padding: resolveSpace(p.padding),
        color: isHeader
          ? "var(--a2ui-color-text-secondary, var(--muted-foreground))"
          : "var(--a2ui-color-text-default, currentColor)",
      }}
    >
      {p.children ? (p.children as ReactNode) : str(p.text)}
    </Tag>
  );
}

/* -------------------------------------------------------------------- List */

const ListMetaContext = createContext<{ marker?: string; gap?: string }>({});

function ListComponent(p: P) {
  const aria = useA2uiAccessibility();
  const marker = str(p.marker) || "bullet";
  const isRow = p.direction === "row";
  const items = asArray<unknown>(p.items);
  const gap = resolveSpace(p.gap) ?? "6px";
  const start = num(p.start) ?? 1;

  if (p.children) {
    return (
      <ListMetaContext.Provider value={{ marker, gap }}>
        <ul
          {...aria}
          className={cn(
            "m-0 flex list-none p-0",
            isRow ? "flex-row flex-wrap" : "flex-col",
          )}
          style={{
            gap,
            alignItems: typeof p.align === "string" ? p.align : undefined,
            flexGrow: num(p.weight),
          }}
        >
          {p.children as ReactNode}
        </ul>
      </ListMetaContext.Provider>
    );
  }

  const ListTag = marker === "number" ? "ol" : "ul";
  return (
    <ListTag
      {...aria}
      start={marker === "number" ? start : undefined}
      className={cn(
        "m-0 flex text-[13.5px]",
        isRow ? "flex-row flex-wrap" : "flex-col",
        marker === "none"
          ? "list-none pl-0"
          : marker === "number"
            ? "list-decimal pl-5"
            : "list-disc pl-5",
      )}
      style={{
        gap,
        color: "var(--a2ui-color-text-default, currentColor)",
        flexGrow: num(p.weight),
      }}
    >
      {items.map((it, i) => {
        if (typeof it === "string" || typeof it === "number") {
          return <li key={i}>{String(it)}</li>;
        }
        if (it && typeof it === "object") {
          const obj = it as Record<string, unknown>;
          return (
            <li key={i} className="flex items-center justify-between gap-3">
              <span>{str(obj.label ?? obj.title ?? obj.text)}</span>
              {obj.value != null ? (
                <span
                  className="text-[12.5px] font-medium tabular-nums"
                  style={{
                    color:
                      "var(--a2ui-color-text-secondary, var(--muted-foreground))",
                  }}
                >
                  {str(obj.value)}
                </span>
              ) : null}
            </li>
          );
        }
        return null;
      })}
    </ListTag>
  );
}

function ListItemComponent(p: P) {
  const aria = useA2uiAccessibility();
  const Icon = iconFor(str(p.icon));
  const onAction =
    typeof p.action === "function" ? (p.action as () => void) : undefined;
  const content = (
    <div className="flex w-full min-w-0 items-center justify-between gap-3">
      <div className="flex min-w-0 items-center gap-2.5">
        {Icon ? (
          <Icon
            className="size-4 shrink-0"
            style={{
              color:
                "var(--a2ui-color-text-secondary, var(--muted-foreground))",
            }}
          />
        ) : null}
        <div className="min-w-0">
          <div className="truncate text-[13.5px] font-medium">
            {str(p.label)}
          </div>
          {p.description ? (
            <div
              className="truncate text-[12px]"
              style={{
                color:
                  "var(--a2ui-color-text-secondary, var(--muted-foreground))",
              }}
            >
              {str(p.description)}
            </div>
          ) : null}
          {p.children as ReactNode}
        </div>
      </div>
      {p.value != null ? (
        <span
          className="shrink-0 text-[12.5px] font-medium tabular-nums"
          style={{
            color: "var(--a2ui-color-text-secondary, var(--muted-foreground))",
          }}
        >
          {str(p.value)}
        </span>
      ) : null}
    </div>
  );

  return (
    <li
      {...aria}
      className="flex min-w-0 items-center rounded-lg px-2 py-1.5"
      style={{
        opacity: p.disabled ? 0.5 : undefined,
      }}
    >
      {onAction ? (
        <button
          type="button"
          disabled={Boolean(p.disabled)}
          onClick={() => onAction()}
          className="flex w-full items-center justify-between gap-2 text-left hover:opacity-80"
        >
          {content}
          <ChevronRight className="size-3.5 shrink-0 opacity-50" />
        </button>
      ) : (
        content
      )}
    </li>
  );
}

/* ------------------------------------------------------------------- Chart */

const STD_AXIS = {
  ticks: { size: 0, padding: 8 },
  line: false,
  tickLabels: { thin: true },
} as const;

const chartSeriesName = (r: { series?: string }) => r.series ?? "Value";

function StandardChartComponent(p: P) {
  const rawData = useMemo(
    () =>
      asArray<Record<string, unknown>>(p.data).filter(
        (d) => !!d && typeof d === "object",
      ),
    [p.data],
  );
  const rawSeries = useMemo(
    () =>
      asArray<unknown>(p.series).map((s, i) => {
        if (typeof s === "string") return { key: s, label: s, color: undefined };
        if (s && typeof s === "object") {
          const o = s as Record<string, unknown>;
          return {
            key: str(o.key) || `y${i}`,
            label: str(o.label ?? o.key) || `Series ${i + 1}`,
            color: typeof o.color === "string" ? o.color : undefined,
          };
        }
        return { key: `y${i}`, label: `Series ${i + 1}`, color: undefined };
      }),
    [p.series],
  );

  const xKey = str(p.xKey) || "x";
  const chartType = str(p.chartType) || "bar";
  const format = (
    p.format === "currency" || p.format === "percent" ? p.format : "number"
  ) as NumberFormat;
  const height = num(p.height) ?? 240;

  const { longRows, seriesNames, colorRange, legend } = useMemo(() => {
    const defs =
      rawSeries.length > 0
        ? rawSeries
        : [{ key: "value", label: "Value", color: undefined }];
    const rows: Row[] = [];
    for (const r of rawData) {
      const xVal = r[xKey];
      if (typeof xVal !== "string" && typeof xVal !== "number") continue;
      for (const s of defs) {
        const yVal = r[s.key];
        if (typeof yVal === "number" && Number.isFinite(yVal)) {
          rows.push({ x: xVal, y: yVal, series: s.label });
        }
      }
    }
    const names = defs.map((d) => d.label);
    const colors = defs.map((d, i) => d.color ?? paletteAt(i));
    return {
      longRows: rows,
      seriesNames: names,
      colorRange: colors,
      legend: names.map((label, i) => ({ label, color: colors[i] })),
    };
  }, [rawData, rawSeries, xKey]);

  const spec = useMemo(() => {
    const showTooltip = p.showTooltip !== false;
    const showGrid = p.showGrid !== false;

    if (chartType === "pie" || chartType === "donut") {
      const sliceData = rawData
        .map((r, i) => {
          const k = str(r[xKey]) || `Item ${i + 1}`;
          const firstKey = rawSeries[0]?.key ?? "value";
          const v =
            typeof r[firstKey] === "number"
              ? (r[firstKey] as number)
              : typeof r.value === "number"
                ? (r.value as number)
                : 0;
          return { label: k, value: Math.max(0, v) };
        })
        .filter((d) => d.value > 0);
      const donut = chartType === "donut" || p.innerRadius != null;
      const labels = sliceData.map((d) => d.label);
      const slices = pie(sliceData, {
        value: "value",
        gapAngle: sliceData.length > 1 ? 0.025 : 0,
      });
      return {
        kind: "pie" as const,
        def: defineChart({
          svgAnimation: true,
          marks: [
            polar({
              inset: 6,
              marks: [
                radialArc(slices, {
                  innerRadius: ({ radius }) => (donut ? radius * 0.56 : 0),
                  cornerRadius: 4,
                  color: "label",
                  key: "label",
                }),
              ],
              scales: { angle: null, radius: null },
            }),
          ],
          scales: { x: null, y: null },
          guides: false,
          margin: 0,
          color: {
            domain: labels,
            range: labels.map((_, i) => paletteAt(i)),
          },
          theme: { ...THEME, focusRing: false },
          ...(showTooltip
            ? {
                tooltip: {
                  use: tooltip,
                  content: (points) => {
                    const pt = points[0];
                    if (!pt) return { rows: [] };
                    const d = pt.datum;
                    return {
                      title: d.label,
                      rows: [
                        {
                          label: "Value",
                          value: fmtValue(d.value, format),
                          color: pt.color,
                        },
                        {
                          label: "Share",
                          value: `${(d.fraction * 100).toFixed(1)}%`,
                        },
                      ],
                    };
                  },
                },
              }
            : {}),
        }),
      };
    }

    const isHorizontal =
      chartType === "horizontalBar" || p.layout === "horizontal";
    const isLine = chartType === "line";
    const isArea = chartType === "area";
    const multi = seriesNames.length > 1;
    const grouped = multi && !p.stacked;
    const barRows = longRows.map((r) => ({ ...r, x: String(r.x) }));
    const cats = Array.from(new Set(barRows.map((r) => r.x)));
    const color = { domain: seriesNames, range: colorRange };
    const valueAxis = {
      line: false,
      ticks: {
        size: 0,
        padding: 8,
        count: 5,
        format: tickFormatter(format),
      },
    } as const;
    const tooltipContent = (
      points: readonly { datum: Row; color: string }[],
    ) => ({
      title: String(points[0]?.datum.x ?? ""),
      rows: points.map((pt) => ({
        label: chartSeriesName(pt.datum),
        value: fmtValue(pt.datum.y, format),
        color: pt.color,
      })),
    });

    if (isHorizontal) {
      const band = () =>
        scaleBand<string>().domain(cats).padding(0.28);
      const radius =
        grouped || !multi
          ? { end: 4 }
          : { end: 4, stack: "outer" as const };
      return {
        kind: "hbar" as const,
        def: defineChart({
          svgAnimation: true,
          marks: [
            barX(barRows, {
              x: "y",
              y: "x",
              z: chartSeriesName,
              color: chartSeriesName,
              layout: grouped
                ? group({ padding: 0.12 })
                : stack({ order: seriesNames }),
              radius,
              maxThickness: 22,
            }),
          ],
          scales: {
            x: {
              scale: scaleLinear,
              nice: true,
              ...(showGrid ? { grid: GRID } : {}),
              axis: valueAxis,
            },
            y: {
              scale: band,
              axis: {
                ...STD_AXIS,
                ticks: {
                  size: 0,
                  padding: 8,
                  format: (v: string) => shortLabel(v, 18),
                },
              },
            },
          },
          color,
          theme: THEME,
          focus: multi ? "group-y" : undefined,
          ...(showTooltip
            ? { tooltip: { use: tooltip, content: tooltipContent } }
            : {}),
        }),
      };
    }

    if (isArea || isLine) {
      const numericX =
        longRows.length > 0 && longRows.every((r) => typeof r.x === "number");
      const xOf = (r: Row) => (numericX ? r.x : String(r.x));
      const xScale = numericX
        ? { scale: scaleLinear, nice: true, axis: STD_AXIS }
        : {
            scale: () =>
              scalePoint<string>()
                .domain(cats)
                .padding(isArea ? 0.02 : 0.25),
            axis: STD_AXIS,
          };
      const yScale = {
        scale: scaleLinear,
        nice: true,
        ...(showGrid ? { grid: GRID } : {}),
        axis: valueAxis,
      };
      if (isArea) {
        return {
          kind: "area" as const,
          def: defineChart({
            svgAnimation: true,
            marks: p.stacked
              ? [
                  areaY(longRows, {
                    x: xOf,
                    y: "y",
                    z: chartSeriesName,
                    color: chartSeriesName,
                    layout: stack({ order: seriesNames }),
                    fillOpacity: 0.55,
                    strokeWidth: 1.5,
                    curve: smoothCurve,
                  }),
                ]
              : [
                  areaY(longRows, {
                    x: xOf,
                    y1: 0,
                    y2: "y",
                    z: chartSeriesName,
                    color: chartSeriesName,
                    fillOpacity: 0.2,
                    curve: smoothCurve,
                  }),
                  lineY(longRows, {
                    x: xOf,
                    y: "y",
                    z: chartSeriesName,
                    color: chartSeriesName,
                    strokeWidth: 2,
                    curve: smoothCurve,
                  }),
                ],
            scales: { x: xScale, y: yScale },
            color,
            theme: THEME,
            clip: true,
            focus: "group-x",
            ...(showTooltip
              ? { tooltip: { use: tooltip, content: tooltipContent } }
              : {}),
          }),
        };
      }
      return {
        kind: "line" as const,
        def: defineChart({
          svgAnimation: true,
          marks: [
            lineY(longRows, {
              x: xOf,
              y: "y",
              z: chartSeriesName,
              color: chartSeriesName,
              strokeWidth: 2.2,
              curve: smoothCurve,
              points: longRows.length <= 16,
            }),
          ],
          scales: { x: xScale, y: yScale },
          color,
          theme: THEME,
          focus: multi ? "group-x" : "nearest-x",
          ...(showTooltip
            ? { tooltip: { use: tooltip, content: tooltipContent } }
            : {}),
        }),
      };
    }

    const barRadius = num(p.barRadius) ?? 4;
    const band = () => scaleBand<string>().domain(cats).padding(0.28);
    const radius =
      grouped || !multi
        ? { end: barRadius }
        : { end: barRadius, stack: "outer" as const };
    return {
      kind: "vbar" as const,
      def: defineChart({
        svgAnimation: true,
        marks: [
          barY(barRows, {
            x: "x",
            y: "y",
            z: chartSeriesName,
            color: chartSeriesName,
            layout: grouped
              ? group({ padding: 0.12 })
              : stack({ order: seriesNames }),
            radius,
            maxThickness: grouped ? 18 : 40,
          }),
        ],
        scales: {
          x: {
            scale: band,
            axis: {
              ...STD_AXIS,
              ticks: {
                size: 0,
                padding: 8,
                format: (v: string) => shortLabel(v, 12),
              },
            },
          },
          y: {
            scale: scaleLinear,
            nice: true,
            ...(showGrid ? { grid: GRID } : {}),
            axis: valueAxis,
          },
        },
        color,
        theme: THEME,
        focus: multi ? "group-x" : undefined,
        ...(showTooltip
          ? { tooltip: { use: tooltip, content: tooltipContent } }
          : {}),
      }),
    };
  }, [
    chartType,
    longRows,
    rawData,
    rawSeries,
    seriesNames,
    colorRange,
    format,
    xKey,
    p.barRadius,
    p.innerRadius,
    p.layout,
    p.showGrid,
    p.showTooltip,
    p.stacked,
  ]);

  const ariaLabel = typeof p.title === "string" ? p.title : "Chart";

  return (
    <ChartFrame
      title={typeof p.title === "string" ? p.title : undefined}
      legend={p.showLegend !== false && legend.length > 1 ? legend : undefined}
      empty={rawData.length === 0}
    >
      <Plot>
        {spec.kind === "pie" ? (
          <TanStackChart
            definition={spec.def}
            height={height}
            ariaLabel={ariaLabel}
          />
        ) : spec.kind === "hbar" ? (
          <TanStackChart
            definition={spec.def}
            height={height}
            ariaLabel={ariaLabel}
          />
        ) : spec.kind === "vbar" ? (
          <TanStackChart
            definition={spec.def}
            height={height}
            ariaLabel={ariaLabel}
          />
        ) : spec.kind === "area" ? (
          <TanStackChart
            definition={spec.def}
            height={height}
            ariaLabel={ariaLabel}
          />
        ) : (
          <TanStackChart
            definition={spec.def}
            height={height}
            ariaLabel={ariaLabel}
          />
        )}
      </Plot>
    </ChartFrame>
  );
}

/* --------------------------------------------------------------------- Map */

function StandardMapComponent(p: P) {
  const markers = asArray<Record<string, unknown>>(p.markers);
  const points = useMemo<MapPoint[]>(() => {
    const out: MapPoint[] = [];
    for (const m of markers) {
      if (!m || typeof m !== "object") continue;
      const lat = num(m.lat);
      const lon = num(m.lng ?? m.lon);
      if (lat == null || lon == null) continue;
      out.push({
        name: str(m.label ?? m.name),
        lat,
        lon,
        description: typeof m.description === "string" ? m.description : undefined,
      });
    }
    return out;
  }, [markers]);

  const route = useMemo(
    () =>
      p.route
        ? (points.map((pt) => [pt.lon, pt.lat]) as [number, number][])
        : undefined,
    [p.route, points],
  );

  const selectedLabel = str(p.selected);
  const activeIdx = selectedLabel
    ? points.findIndex((pt) => pt.name === selectedLabel)
    : -1;

  return (
    <div
      className="w-full min-w-0 overflow-hidden border"
      style={{
        height: num(p.height) ?? 240,
        borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
        borderRadius: "var(--a2ui-radius-lg, 12px)",
      }}
    >
      {points.length > 0 ? (
        <MapCanvas
          points={points}
          route={route}
          zoom={num(p.zoom)}
          active={activeIdx >= 0 ? activeIdx : null}
          onActivate={(idx) => {
            if (idx != null && points[idx] && typeof p.setSelected === "function") {
              (p.setSelected as (s: string) => void)(points[idx].name);
            }
          }}
        />
      ) : (
        <div className="a2-shimmer grid h-full w-full place-items-center text-[12px] text-muted-foreground">
          Waiting for locations
        </div>
      )}
    </div>
  );
}

/* ------------------------------------------------------------------- Media */

const IMAGE_VARIANT: Record<string, CSSProperties> = {
  icon: { width: 24, height: 24 },
  avatar: { width: 40, height: 40, borderRadius: "9999px" },
  smallFeature: { width: 96, height: 72 },
  mediumFeature: { width: "100%", maxHeight: 220 },
  largeFeature: { width: "100%", maxHeight: 340 },
  header: { width: "100%", aspectRatio: "16 / 9" },
};

function ImageComponent(p: P) {
  const aria = useA2uiAccessibility();
  const [failed, setFailed] = useState(false);
  const [open, setOpen] = useState(false);
  const url = str(p.url);
  if (failed && p.hideOnFailure) return null;

  const variantStyle = IMAGE_VARIANT[str(p.variant)] ?? {};
  const fit = p.fit === "scaleDown" ? "scale-down" : str(p.fit) || "cover";

  const style: CSSProperties = {
    ...variantStyle,
    objectFit: fit as CSSProperties["objectFit"],
    objectPosition: typeof p.position === "string" ? p.position : undefined,
    aspectRatio: typeof p.aspectRatio === "string" ? p.aspectRatio : variantStyle.aspectRatio,
    borderRadius: resolveRadius(p.radius) ?? variantStyle.borderRadius ?? "var(--a2ui-radius-md, 10px)",
    width: resolveSize(p.width) ?? variantStyle.width ?? "100%",
    height: resolveSize(p.height) ?? variantStyle.height,
    maxWidth: resolveSize(p.maxWidth),
    maxHeight: resolveSize(p.maxHeight) ?? variantStyle.maxHeight,
    minWidth: resolveSize(p.minWidth),
    minHeight: resolveSize(p.minHeight),
    background: resolveBackground(p.background),
    flexGrow: num(p.weight),
    border: p.frame
      ? "1px solid var(--a2ui-color-border-default, var(--a2-line))"
      : undefined,
  };

  if (failed || !url) {
    return (
      <div
        {...aria}
        style={style}
        className="grid min-h-20 place-items-center bg-black/[0.04] px-3 text-[12px] text-muted-foreground dark:bg-white/[0.04]"
      >
        {str(p.fallback) || str(p.description) || "Image unavailable"}
      </div>
    );
  }

  return (
    <>
      <div className={cn("relative overflow-hidden", Boolean(p.hoverZoom) && "group")}>
        {/* eslint-disable-next-line @next/next/no-img-element */}
        <img
          {...aria}
          src={url}
          alt={str(p.description)}
          style={style}
          onError={() => setFailed(true)}
          onClick={p.lightbox !== false ? () => setOpen(true) : undefined}
          className={cn(
            "block",
            p.lightbox !== false && "cursor-zoom-in",
            Boolean(p.hoverZoom) && "transition duration-300 group-hover:scale-[1.03]",
          )}
        />
      </div>
      {open ? (
        <div
          className="fixed inset-0 z-50 grid place-items-center bg-black/80 p-4"
          onClick={() => setOpen(false)}
        >
          <button
            type="button"
            aria-label="Close"
            onClick={() => setOpen(false)}
            className="absolute right-4 top-4 rounded-full bg-white/10 p-2 text-white"
          >
            <X className="size-4" />
          </button>
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img
            src={url}
            alt={str(p.description)}
            className="max-h-[85vh] max-w-[90vw] rounded-lg object-contain"
          />
        </div>
      ) : null}
    </>
  );
}

const ICON_SIZE: Record<string, number> = {
  xs: 14,
  sm: 16,
  md: 20,
  lg: 24,
  xl: 32,
};

function IconComponent(p: P) {
  const aria = useA2uiAccessibility();
  const Icon = iconFor(str(p.name));
  if (!Icon) return null;
  const px =
    typeof p.size === "number"
      ? p.size
      : ICON_SIZE[str(p.size)] ?? 18;
  const strokeWidth =
    p.strokeWeight === "thin"
      ? 1.5
      : p.strokeWeight === "bold"
        ? 2.5
        : 2;

  return (
    <span
      {...aria}
      aria-label={str(p.label) || str(p.name)}
      title={str(p.label) || undefined}
      className={cn("inline-flex items-center justify-center", !p.inline && "shrink-0")}
      style={{
        color: resolveTextColor(p.color) ?? "currentColor",
        flexGrow: num(p.weight),
      }}
    >
      <Icon width={px} height={px} strokeWidth={strokeWidth} aria-hidden />
    </span>
  );
}

function FaviconComponent(p: P) {
  const [failed, setFailed] = useState(false);
  const size = num(p.size) ?? 16;
  const rawUrl = str(p.url);
  let domain = rawUrl;
  try {
    domain = new URL(rawUrl.startsWith("http") ? rawUrl : `https://${rawUrl}`).hostname;
  } catch {}
  if (failed || !domain) {
    return <Globe style={{ width: size, height: size }} className="shrink-0 opacity-60" />;
  }
  return (
    /* eslint-disable-next-line @next/next/no-img-element */
    <img
      src={`https://www.google.com/s2/favicons?domain=${encodeURIComponent(domain)}&sz=64`}
      alt={str(p.alt) || domain}
      width={size}
      height={size}
      onError={() => setFailed(true)}
      className={cn(
        "shrink-0 rounded-sm",
        Boolean(p.frame) && "border border-[var(--a2ui-color-border-subtle,var(--a2-line))] p-0.5",
        Boolean(p.inline) && "inline-block align-text-bottom",
      )}
    />
  );
}

const SVG_TONES: Record<string, string> = {
  warning: "var(--a2ui-chart-3, #f59e0b)",
  success: "var(--a2ui-chart-2, #10b981)",
  info: "var(--a2ui-chart-1, #0ea5e9)",
  danger: "var(--a2ui-chart-5, #ef4444)",
  accent: "var(--a2ui-color-accent, #7c3aed)",
  discovery: "var(--a2ui-chart-4, #8b5cf6)",
};

const svgColor = (c: unknown): string | undefined => {
  if (typeof c !== "string" || !c) return undefined;
  return SVG_TONES[c] ?? c;
};

function SvgComponent(p: P) {
  const aria = useA2uiAccessibility();
  const w = resolveSize(p.width ?? p.size) ?? "100%";
  const h = resolveSize(p.height);

  return (
    <svg
      {...aria}
      role={p.label ? "img" : undefined}
      aria-label={typeof p.label === "string" ? p.label : undefined}
      viewBox={str(p.viewBox) || "0 0 100 100"}
      preserveAspectRatio={
        typeof p.preserveAspectRatio === "string"
          ? p.preserveAspectRatio
          : undefined
      }
      fill={svgColor(p.fill) ?? "none"}
      stroke={svgColor(p.stroke)}
      strokeWidth={num(p.strokeWidth)}
      strokeLinecap={
        typeof p.strokeLinecap === "string"
          ? (p.strokeLinecap as SVGAttributes<SVGSVGElement>["strokeLinecap"])
          : undefined
      }
      strokeLinejoin={
        typeof p.strokeLinejoin === "string"
          ? (p.strokeLinejoin as SVGAttributes<SVGSVGElement>["strokeLinejoin"])
          : undefined
      }
      style={{
        width: w,
        height: h,
        color: resolveTextColor(p.color),
        maxWidth: "100%",
      }}
    >
      {asArray<Record<string, unknown>>(p.rects).map((r, i) => (
        <rect
          key={`r-${i}`}
          x={num(r.x)}
          y={num(r.y)}
          width={num(r.width)}
          height={num(r.height)}
          rx={num(r.rx)}
          fill={svgColor(r.fill)}
          stroke={svgColor(r.stroke)}
          opacity={num(r.opacity)}
        />
      ))}
      {asArray<Record<string, unknown>>(p.circles).map((c, i) => (
        <circle
          key={`c-${i}`}
          cx={num(c.cx)}
          cy={num(c.cy)}
          r={num(c.r)}
          fill={svgColor(c.fill)}
          stroke={svgColor(c.stroke)}
          opacity={num(c.opacity)}
        />
      ))}
      {asArray<Record<string, unknown>>(p.lines).map((l, i) => (
        <line
          key={`l-${i}`}
          x1={num(l.x1)}
          y1={num(l.y1)}
          x2={num(l.x2)}
          y2={num(l.y2)}
          stroke={svgColor(l.stroke)}
          strokeWidth={num(l.strokeWidth)}
        />
      ))}
      {asArray<Record<string, unknown>>(p.paths).map((pt, i) => (
        <path
          key={`p-${i}`}
          d={str(pt.d)}
          fill={svgColor(pt.fill)}
          stroke={svgColor(pt.stroke)}
          strokeWidth={num(pt.strokeWidth)}
          opacity={num(pt.opacity)}
        />
      ))}
      {asArray<Record<string, unknown>>(p.texts).map((t, i) => (
        <text
          key={`t-${i}`}
          x={num(t.x)}
          y={num(t.y)}
          fill={svgColor(t.fill) ?? "currentColor"}
          fontSize={num(t.fontSize)}
        >
          {str(t.text)}
        </text>
      ))}
    </svg>
  );
}

function VideoComponent(p: P) {
  const aria = useA2uiAccessibility();
  return (
    <figure
      {...aria}
      className="flex w-full min-w-0 flex-col gap-1.5"
      style={{
        width: resolveSize(p.width),
        maxWidth: resolveSize(p.maxWidth),
        flexGrow: num(p.weight),
      }}
    >
      <video
        src={str(p.url)}
        poster={typeof p.posterUrl === "string" ? p.posterUrl : undefined}
        controls
        className="w-full overflow-hidden border bg-black"
        style={{
          aspectRatio: typeof p.aspectRatio === "string" ? p.aspectRatio : "16 / 9",
          borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
          borderRadius: "var(--a2ui-radius-lg, 12px)",
        }}
      />
      {p.title ? (
        <figcaption
          className="text-[12px]"
          style={{
            color: "var(--a2ui-color-text-secondary, var(--muted-foreground))",
          }}
        >
          {str(p.title)}
        </figcaption>
      ) : null}
    </figure>
  );
}

function AudioPlayerComponent(p: P) {
  const aria = useA2uiAccessibility();
  return (
    <div
      {...aria}
      className="flex w-full min-w-0 flex-col gap-2 border p-3"
      style={{
        borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
        borderRadius: "var(--a2ui-radius-lg, 12px)",
        background: "var(--a2ui-color-surface, var(--a2-surface))",
        flexGrow: num(p.weight),
      }}
    >
      {p.description ? (
        <span className="text-[12.5px] font-medium">{str(p.description)}</span>
      ) : null}
      <audio src={str(p.url)} controls className="w-full" />
    </div>
  );
}

function HtmlViewComponent(p: P) {
  const aria = useA2uiAccessibility();
  return (
    <div
      {...aria}
      className="w-full min-w-0 overflow-hidden border"
      style={{
        borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
        borderRadius: "var(--a2ui-radius-lg, 12px)",
        background: "#ffffff",
        width: resolveSize(p.width),
      }}
    >
      <iframe
        title={str(p.title) || "HTML view"}
        srcDoc={str(p.html)}
        sandbox=""
        className="w-full border-0"
        style={{ height: resolveSize(p.height) ?? 180 }}
      />
    </div>
  );
}

function LinkCardComponent(p: P) {
  const aria = useA2uiAccessibility();
  const href = str(p.href);
  let host = str(p.domain);
  if (!host && href) {
    try {
      host = new URL(href).hostname;
    } catch {}
  }

  return (
    <a
      {...aria}
      href={/^https?:/i.test(href) ? href : undefined}
      target="_blank"
      rel="noopener noreferrer"
      onClick={() => {
        if (typeof p.onClick === "function") {
          (p.onClick as (a: object) => void)({});
        }
      }}
      className="flex w-full min-w-0 items-center justify-between gap-3 border p-3.5 transition hover:opacity-90"
      style={{
        borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
        borderRadius: "var(--a2ui-radius-lg, 12px)",
        background: "var(--a2ui-color-surface, var(--a2-surface))",
      }}
    >
      <div className="flex min-w-0 flex-1 flex-col gap-1">
        {host ? (
          <div
            className="flex items-center gap-1.5 text-[11.5px]"
            style={{
              color:
                "var(--a2ui-color-text-secondary, var(--muted-foreground))",
            }}
          >
            {p.favicon !== false ? <FaviconComponent url={href} size={14} /> : null}
            <span className="truncate">{host}</span>
          </div>
        ) : null}
        <div className="truncate text-[13.5px] font-semibold">
          {str(p.title) || href}
        </div>
        {p.description ? (
          <div
            className="line-clamp-2 text-[12px]"
            style={{
              color:
                "var(--a2ui-color-text-secondary, var(--muted-foreground))",
            }}
          >
            {str(p.description)}
          </div>
        ) : null}
      </div>
      {typeof p.image === "string" && p.image ? (
        /* eslint-disable-next-line @next/next/no-img-element */
        <img
          src={p.image}
          alt=""
          className="size-16 shrink-0 rounded-md object-cover"
        />
      ) : (
        <ExternalLink className="size-4 shrink-0 opacity-50" />
      )}
    </a>
  );
}

function CitationComponent(p: P) {
  const aria = useA2uiAccessibility();
  const url = str(p.url);
  let source = str(p.source);
  if (!source && url) {
    try {
      source = new URL(url).hostname;
    } catch {}
  }

  return (
    <div
      {...aria}
      className="flex w-full min-w-0 flex-col gap-1 border px-3.5 py-2.5 text-[12.5px]"
      style={{
        borderColor: "var(--a2ui-color-border-subtle, var(--a2-line))",
        borderRadius: "var(--a2ui-radius-md, 10px)",
        background: "var(--a2ui-color-surface-soft, rgba(128,128,128,0.04))",
      }}
    >
      <div className="flex items-center gap-2">
        <span
          className="inline-flex min-w-5 items-center justify-center rounded-full px-1.5 py-0.5 text-[11px] font-semibold"
          style={{
            background: "var(--a2ui-color-surface-secondary, var(--a2-well))",
          }}
        >
          {str(p.label) || str(p.index ?? 1)}
        </span>
        {/^https?:/i.test(url) ? (
          <a
            href={url}
            target="_blank"
            rel="noopener noreferrer"
            className="truncate font-medium underline underline-offset-2"
          >
            {str(p.title) || source || url}
          </a>
        ) : (
          <span className="truncate font-medium">{str(p.title) || source}</span>
        )}
        {source ? (
          <span
            className="ml-auto shrink-0 text-[11px]"
            style={{
              color:
                "var(--a2ui-color-text-secondary, var(--muted-foreground))",
            }}
          >
            {source}
          </span>
        ) : null}
      </div>
      {p.snippet ? (
        <p
          className="m-0 line-clamp-2 text-[12px]"
          style={{
            color: "var(--a2ui-color-text-secondary, var(--muted-foreground))",
          }}
        >
          {str(p.snippet)}
        </p>
      ) : null}
    </div>
  );
}

function FollowUpComponent(p: P) {
  const aria = useA2uiAccessibility();
  const items = asArray<unknown>(p.items).map((it) => {
    if (typeof it === "string") return { label: it, message: it };
    if (it && typeof it === "object") {
      const o = it as Record<string, unknown>;
      const label = str(o.label ?? o.title ?? o.message);
      return { label, message: str(o.message ?? o.prompt) || label };
    }
    return { label: "", message: "" };
  }).filter((it) => it.label);

  return (
    <div {...aria} className="flex w-full min-w-0 flex-col gap-2">
      {p.title ? (
        <span
          className="text-[12px] font-medium"
          style={{
            color: "var(--a2ui-color-text-secondary, var(--muted-foreground))",
          }}
        >
          {str(p.title)}
        </span>
      ) : null}
      <div className="flex flex-wrap gap-2">
        {items.map((it, i) => (
          <button
            key={i}
            type="button"
            onClick={() => {
              if (typeof p.onFollowUp === "function") {
                (p.onFollowUp as (args: Record<string, unknown>) => void)({
                  label: it.label,
                  message: it.message,
                  prompt: it.message,
                });
              }
            }}
            className="inline-flex items-center gap-1.5 rounded-full border px-3 py-1.5 text-[12.5px] font-medium transition hover:opacity-85"
            style={{
              borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
              background: "var(--a2ui-color-surface, var(--a2-surface))",
              color: "var(--a2ui-color-text-default, currentColor)",
            }}
          >
            <span>{it.label}</span>
            <ChevronRight className="size-3.5 opacity-60" />
          </button>
        ))}
      </div>
    </div>
  );
}

function EntityCardComponent(p: P) {
  const aria = useA2uiAccessibility();
  const horizontal = p.layout === "horizontal";
  const badge =
    p.badge && typeof p.badge === "object"
      ? (p.badge as Record<string, unknown>)
      : null;
  const actions = asArray<Record<string, unknown>>(p.actions);
  const rating = num(p.rating);
  const ratingCount = num(p.ratingCount);

  return (
    <div
      {...aria}
      className={cn(
        "flex w-full min-w-0 overflow-hidden border",
        horizontal ? "flex-row" : "flex-col",
      )}
      style={{
        width: resolveSize(p.width),
        borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
        borderRadius: "var(--a2ui-radius-lg, 14px)",
        background: "var(--a2ui-color-surface, var(--a2-surface))",
      }}
    >
      {typeof p.image === "string" && p.image ? (
        /* eslint-disable-next-line @next/next/no-img-element */
        <img
          src={p.image}
          alt={str(p.title)}
          className={cn(
            "object-cover",
            horizontal ? "w-32 shrink-0" : "w-full",
          )}
          style={{
            aspectRatio: !horizontal
              ? str(p.imageAspectRatio) || "4 / 3"
              : undefined,
          }}
        />
      ) : null}
      <div className="flex min-w-0 flex-1 flex-col gap-1.5 p-4">
        <div className="flex items-start justify-between gap-2">
          <div className="min-w-0">
            <div className="truncate text-[14.5px] font-semibold">
              {str(p.title)}
            </div>
            {p.subtitle ? (
              <div
                className="truncate text-[12px]"
                style={{
                  color:
                    "var(--a2ui-color-text-secondary, var(--muted-foreground))",
                }}
              >
                {str(p.subtitle)}
              </div>
            ) : null}
          </div>
          {badge?.label ? (
            <span
              className="shrink-0 rounded-full border px-2 py-0.5 text-[11px] font-medium"
              style={{
                borderColor:
                  "var(--a2ui-color-border-success, rgba(16,185,129,0.35))",
                background:
                  "var(--a2ui-color-success, rgba(16,185,129,0.1))",
                color: "var(--a2ui-color-text-success, #059669)",
              }}
            >
              {str(badge.label)}
            </span>
          ) : null}
        </div>
        {p.description ? (
          <p
            className="m-0 line-clamp-3 text-[12.5px] leading-relaxed"
            style={{
              color:
                "var(--a2ui-color-text-secondary, var(--muted-foreground))",
            }}
          >
            {str(p.description)}
          </p>
        ) : null}
        {p.meta || rating != null ? (
          <div className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-[12px]">
            {p.meta ? (
              <span className="font-semibold tabular-nums">{str(p.meta)}</span>
            ) : null}
            {rating != null ? (
              <span className="inline-flex items-center gap-1 tabular-nums text-amber-600 dark:text-amber-300">
                <Star className="size-3.5 fill-current" />
                {rating.toFixed(1)}
                {ratingCount != null ? (
                  <span
                    style={{
                      color:
                        "var(--a2ui-color-text-secondary, var(--muted-foreground))",
                    }}
                  >
                    ({ratingCount})
                  </span>
                ) : null}
              </span>
            ) : null}
          </div>
        ) : null}
        {actions.length > 0 ? (
          <div className="mt-2 flex flex-wrap gap-2">
            {actions.map((act, i) => (
              <button
                key={i}
                type="button"
                onClick={() => {
                  if (typeof act.href === "string" && /^https?:/i.test(act.href)) {
                    window.open(act.href, "_blank", "noopener,noreferrer");
                  } else if (typeof p.onAction === "function") {
                    (p.onAction as (args: object) => void)({ action: act });
                  }
                }}
                className="rounded-lg border px-3 py-1 text-[12px] font-medium transition hover:opacity-85"
                style={{
                  borderColor:
                    "var(--a2ui-color-border-default, var(--a2-line))",
                }}
              >
                {str(act.label)}
              </button>
            ))}
          </div>
        ) : null}
      </div>
    </div>
  );
}

function ImageGridComponent(p: P) {
  const aria = useA2uiAccessibility();
  const images = asArray<Record<string, unknown>>(p.images);
  const cols = Math.max(1, num(p.columns) ?? 3);
  const bento = p.layout === "bento";
  return (
    <div
      {...aria}
      className="grid w-full min-w-0"
      style={{
        gridTemplateColumns: `repeat(${cols}, minmax(0, 1fr))`,
        gap: resolveSpace(p.gap) ?? "8px",
      }}
    >
      {images.map((img, i) => (
        <div
          key={i}
          className={cn(
            "overflow-hidden border",
            bento && i === 0 && images.length > 2 && "col-span-2 row-span-2",
          )}
          style={{
            borderColor: "var(--a2ui-color-border-subtle, var(--a2-line))",
            borderRadius: "var(--a2ui-radius-md, 10px)",
          }}
        >
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img
            src={str(img.url)}
            alt={str(img.description)}
            className="size-full object-cover"
            style={{ aspectRatio: str(p.aspectRatio) || "1 / 1" }}
          />
        </div>
      ))}
    </div>
  );
}

export const dataMediaStandardRenderers = {
  Table: TableComponent,
  TableSection: TableSectionComponent,
  TableRow: TableRowComponent,
  TableCell: TableCellComponent,
  List: ListComponent,
  ListItem: ListItemComponent,
  Chart: StandardChartComponent,
  Map: StandardMapComponent,
  Image: ImageComponent,
  Icon: IconComponent,
  Favicon: FaviconComponent,
  Svg: SvgComponent,
  Video: VideoComponent,
  AudioPlayer: AudioPlayerComponent,
  HtmlView: HtmlViewComponent,
  LinkCard: LinkCardComponent,
  Citation: CitationComponent,
  FollowUp: FollowUpComponent,
  EntityCard: EntityCardComponent,
  ImageGrid: ImageGridComponent,
};
