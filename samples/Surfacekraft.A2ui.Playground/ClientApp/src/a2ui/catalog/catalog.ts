"use client";

/**
 * The playground's A2UI 1.0 catalog (`@/lib/a2ui-engine`).
 *
 * `standardUI` brings the 69 standard components (Column, Row, Grid, Card,
 * Tabs, Text, Title, Button, TextField, Chart, Map, Table, ...). On top of it
 * sit the playground's own components: KPIs, TanStack charts, MapLibre maps,
 * extra inputs and domain cards. A name may come from only one place
 * (`createA2uiCatalog` throws on a duplicate), so the playground's old
 * Column, Card, Button and the rest were dropped for the standard ones.
 *
 * Each of our components renders inside a `display: contents` element that
 * carries its A2UI type, so the build log can find it in the DOM without
 * changing any layout. The standard components get the same marker (`.a2-std`,
 * through `overrides`), so the playground can point at any component on screen
 * from the line that wrote it.
 *
 * `Blueprint` is an internal stand-in the agent emits for a component whose
 * id has arrived but whose props are still streaming (and for every leaf of a
 * fixed template before its data lands). The composer prompt never lists it.
 */
import { createElement } from "react";
import type { ComponentType } from "react";
import { createA2uiCatalog } from "@/lib/a2ui-engine";
import type { A2uiTheme } from "@/lib/a2ui-engine";
import { standardUI } from "@/a2ui/standard";
import { z } from "zod";
import { useOverride } from "@/design-systems/overrides";
import type { ComponentName } from "./definitions";
import { ownEntries } from "./entries";
import { CATALOG_ID } from "./ids";
import { BlueprintFrame } from "./renderers/blueprint";
import { chartRenderers } from "./renderers/charts";
import { contentRenderers } from "./renderers/content";
import { dataRenderers } from "./renderers/data";
import { domainRenderers } from "./renderers/domain";
import { feedbackRenderers } from "./renderers/feedback";
import { graphRenderers } from "./renderers/graphs";
import { inputRenderers } from "./renderers/inputs";
import { layoutRenderers } from "./renderers/layout";
import { mapRenderers } from "./renderers/maps";
import type { Renderer } from "./renderers/types";

export const renderers: { [K in ComponentName]: Renderer<K> } = {
  ...layoutRenderers,
  ...contentRenderers,
  ...dataRenderers,
  ...chartRenderers,
  ...graphRenderers,
  ...mapRenderers,
  ...inputRenderers,
  ...feedbackRenderers,
  ...domainRenderers,
};

/** Internal stand-in: `{ component: "Blueprint", of: "Stat", h?: 96 }`. */
export const BLUEPRINT = "Blueprint";
export const blueprintSchema = z.object({
  of: z.string().optional(),
  h: z.number().optional(),
  state: z.string().optional(),
});

export type AnyRender = ComponentType<{ props: Record<string, unknown> }>;

/**
 * Wraps a renderer in its `.a2-node` and turns the `onAction` event into the `action` closure renderers call.
 * The selected design system can draw it with a component of its own (`src/design-systems`).
 */
export function node(name: string, Render: AnyRender) {
  function Node(engineProps: Record<string, unknown>) {
    const Swapped = useOverride("own", name) as AnyRender | undefined;
    const { onAction, ...rest } = engineProps as {
      onAction?: (args: object) => Promise<unknown>;
    } & Record<string, unknown>;
    const props = onAction
      ? { ...rest, action: () => void onAction({}) }
      : rest;
    return createElement(
      "div",
      { className: "a2-node", "data-a2-type": name },
      createElement(Swapped ?? Render, { props }),
    );
  }
  Node.displayName = `A2UI(${name})`;
  return Node;
}

const own = ownEntries((name) =>
  node(name, renderers[name] as unknown as AnyRender),
);

/**
 * A standard component, unchanged, inside a `display: contents` span with its A2UI type. A span, not a div:
 * standard components can sit inside inline content. `.a2-std` is not `.a2-node`, so the paint-in motion
 * rules for our own components leave it alone.
 */
function marked(name: string, Base: ComponentType<Record<string, unknown>>) {
  function Std(props: Record<string, unknown>) {
    const Swapped = useOverride("standard", name) as
      | ComponentType<Record<string, unknown>>
      | undefined;
    return createElement(
      "span",
      { className: "a2-std", "data-a2-type": name },
      createElement(Swapped ?? Base, props),
    );
  }
  Std.displayName = `A2UI(${name})`;
  return Std;
}

export const markedStandard = Object.fromEntries(
  [...standardUI.components].map(([name, c]) => [
    name,
    {
      component: marked(
        name,
        c.component as unknown as ComponentType<Record<string, unknown>>,
      ),
    },
  ]),
);

export const playgroundUI = createA2uiCatalog({
  id: CATALOG_ID,
  extends: [standardUI],
  overrides: markedStandard as never,
  components: {
    ...(own as unknown as Record<
      ComponentName,
      { component: ComponentType<never>; props: z.ZodObject<z.ZodRawShape> }
    >),
    [BLUEPRINT]: {
      component: node(BLUEPRINT, BlueprintFrame as unknown as AnyRender),
      props: blueprintSchema,
    },
  },
});

/** The playground's palette for the standard components (`--a2ui-*`): Alabaster light, and Obsidian dark under `.dark`. */
export const playgroundTheme: A2uiTheme = {
  "--a2ui-font-family":
    "var(--font-sans), ui-sans-serif, system-ui, sans-serif",
  "--a2ui-color-surface": "#ffffff",
  "--a2ui-color-surface-secondary": "#f1f5f9",
  "--a2ui-color-surface-elevated": "#ffffff",
  "--a2ui-color-surface-soft": "rgba(15, 23, 42, 0.03)",
  "--a2ui-color-panel": "#ffffff",
  "--a2ui-color-border-default": "#cbd5e1",
  "--a2ui-color-border-subtle": "#e2e8f0",
  "--a2ui-color-border-strong": "#94a3b8",
  "--a2ui-color-text-default": "#0f172a",
  "--a2ui-color-text-secondary": "#475569",
  "--a2ui-color-accent": "#4338ca",
  "--a2ui-color-on-accent": "#ffffff",
  "--a2ui-chart-1": "#4338ca",
  "--a2ui-chart-2": "#0369a1",
  "--a2ui-chart-3": "#047857",
  "--a2ui-chart-4": "#b45309",
  "--a2ui-chart-5": "#dc2626",
  "--a2ui-chart-6": "#64748b",
  "--a2ui-radius-lg": "10px",
  dark: {
    "--a2ui-color-surface": "#121722",
    "--a2ui-color-surface-secondary": "#171e2c",
    "--a2ui-color-surface-elevated": "#171e2c",
    "--a2ui-color-surface-soft": "rgba(148, 163, 184, 0.06)",
    "--a2ui-color-panel": "#121722",
    "--a2ui-color-border-default": "#242d3f",
    "--a2ui-color-border-subtle": "#1b2232",
    "--a2ui-color-border-strong": "#334155",
    "--a2ui-color-text-default": "#f8fafc",
    "--a2ui-color-text-secondary": "#94a3b8",
    "--a2ui-color-accent": "#818cf8",
    "--a2ui-color-on-accent": "#0b0e14",
    "--a2ui-chart-1": "#38bdf8",
    "--a2ui-chart-2": "#818cf8",
    "--a2ui-chart-3": "#34d399",
    "--a2ui-chart-4": "#fbbf24",
    "--a2ui-chart-5": "#f87171",
    "--a2ui-chart-6": "#94a3b8",
    "--a2ui-radius-lg": "10px",
  },
};
