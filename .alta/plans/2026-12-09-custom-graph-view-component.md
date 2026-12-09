---
title: Add Custom A2UI GraphView Component for Graph Visualization
status: done
created: 2026-12-09
summary: Add a general-purpose interactive GraphView custom A2UI 1.0 component (nodes, edges, layered/force/radial/grid layouts, pan/zoom/drag, neighborhood spotlight, writable selectedNode binding, and onAction event) across the Playground and Code Analyzer catalogs, export updated JSON schemas, wire docs/samples/prompts/Blueprint streaming, and add full .NET SDK, Roslyn SourceGenerator, and frontend layout verification tests.
---

# Add Custom A2UI `GraphView` Component

When this plan is implemented, **Surfacekraft** gains a general-purpose, interactive **`GraphView`** custom A2UI v1.0 component for visualizing arbitrary graph structures (system architectures, workflows, state machines, knowledge graphs, org charts, call graphs, and networks).

It integrates end to end across the repository:
1. **TypeScript Zod catalog definition** exported into A2UI v1.0 JSON Schema (`catalog.json`, `inference-catalog.json`, `code-analyzer-catalog.json`, `code-analyzer-inference-catalog.json`).
2. **Zero-dependency pure TypeScript layout engine + interactive SVG canvas** (`layered`, `force`, `radial`, and `grid` layouts) themed with Surfacekraft's Obsidian/Alabaster CSS tokens so it works seamlessly across Light/Dark mode and all four Playground design systems (`A2UI`, `shadcn/ui`, `Material 3`, `BYOC`).
3. **Full .NET SDK & Roslyn SourceGenerator compatibility** (`A2uiValidator`, `ExpressFormat` + `ExpressDecompiler`, `DirectJsonFormat`, `CSharpSurfaceFormatter`, and compile-time strongly-typed `PlaygroundCatalog.GraphView(...)` generation).
4. **Playground docs gallery, live preview, Blueprint streaming frame, example prompts, JSON starter, and test coverage.**

---

## Architecture & Data Flow

```mermaid
flowchart LR
  subgraph Def["Single Source of Truth (ClientApp)"]
    ZOD["definitions/graphs.ts<br/>GraphView Zod schema<br/>(nodes, edges, layout, writable selectedNode, onAction)"]
    EXP["scripts/export-catalog.ts<br/>pnpm catalog:export"]
    JSON["src/a2ui/export/*.json<br/>catalog + inference catalogs"]
    ZOD --> EXP --> JSON
  end

  subgraph DotNet[".NET 10 Backend, SDK & SourceGenerator"]
    CAT["CatalogService & A2uiGenerator<br/>Express & DirectJson prompts + validation"]
    FMT["ExpressDecompiler &<br/>CSharpSurfaceFormatter"]
    SG["Surfacekraft.A2ui.SourceGenerator<br/>Playground.GraphView + typed models"]
    JSON --> CAT
    JSON --> FMT
    JSON --> SG
  end

  subgraph Browser["Browser Runtime & Docs (ClientApp)"]
    ENG["A2uiSurfaceView<br/>resolves @path/@call, writable setSelectedNode, onAction"]
    REN["renderers/graphs.tsx<br/>GraphView card wrapper"]
    LAY["renderers/graph/layout.ts<br/>cleanGraph + layered/force/radial/grid"]
    SVG["renderers/graph/graph-canvas.tsx<br/>pan/zoom, drag, spotlight, inspector"]
    DOCS["/components & /components/GraphView<br/>tile-sizes, samples/graphs.ts, source.ts"]
    CAT -- "AG-UI SSE<br/>a2ui-surface ops" --> ENG
    ENG --> REN --> LAY --> SVG
    ZOD --> DOCS
    REN --> DOCS
  end
```

---

## Key Design Decisions

| Decision | Choice | Rationale |
| --- | --- | --- |
| **Component name & collision safety** | Name the component **`GraphView`** | Mirrors `MapView` in `definitions/maps.ts`, avoids generic `Graph` ambiguity, avoids colliding with Code Analyzer's `DependencyGraph`, and has zero overlap with the 69 `standardUI` components in `standard-manifest.json`. |
| **Category & catalog scope** | Categorize under **`"Charts"`** in dedicated `definitions/graphs.ts` + `renderers/graphs.tsx`; spread into both **`playground/v1`** and **`code-analyzer/v1`** | Keeps `charts.tsx` (1,717 lines) from growing further while keeping `source.ts` code slicing clean (`^ {2}GraphView:`). `code-analyzer` already spreads all `Charts` components, so spreading `graphDefinitions` / `graphRenderers` there gives Code Analyzer general call/flow graph capabilities alongside its domain-specific `DependencyGraph` without changing `DependencyGraph`'s existing schema or tests. *(Can be restricted to `playground/v1` only if preferred.)* |
| **Rendering & layout engine** | **Zero-dependency pure TypeScript layout engine (`renderers/graph/layout.ts`) + interactive SVG viewport (`renderers/graph/graph-canvas.tsx`)** | Matches how `renderers/map/geo.ts` separates pure logic from React rendering. Keeps `ClientApp/package.json` lean, works cleanly with Next.js static export (`next export`) and SSR with no WebGL/worker setup, produces **deterministic, jitter-free layouts** while A2UI Express streams nodes/edges incrementally, and inherits `--a2-*` / `--ts-chart-*` CSS variables automatically across Dark/Light mode and all 4 design systems. If very large graphs (>200 nodes) are needed later, an external engine (`@xyflow/react` + `elkjs`) can swap behind `graph-canvas.tsx` without changing the A2UI catalog schema. |
| **Interactive state & A2UI 1.0 actions** | Support **`writable: ["selectedNode"]`** plus **`onAction`** | `runtime.tsx` already generates `setSelectedNode` for any prop in `writable` when bound to `{ "@path": "/..." }`. Clicking a node updates local selection and writes back to the surface data model, so an agent can bind `selectedNode: { "@path": "/graph/selected" }` and read it in `onAction` or a sibling `Button`'s event context—100% idiomatic A2UI 1.0 with no runtime engine hacks. |
| **Roslyn SourceGenerator & Express DSL safety** | Flat, explicit primitives and enums on `nodes` and `edges` (`id`, `label`, `source`, `target`, etc.); no reserved v1.0 property names | Avoids `V10BaseReservedPropertyNames` (`Component`, `Id`, `Metadata`, `CatalogId`, `Accessibility`, `Extensions`) on the component itself, uses `source`/`target` consistent with `SankeyChart`, and generates clean C# records/enums in `Surfacekraft.A2ui.SourceGenerator` (`Playground.GraphView`, node/edge item models, layout/direction/shape/style enums). |
| **Streaming safety** | `cleanGraph()` normalizes partial arrays, skips incomplete items, deduplicates node IDs, and either drops dangling edges or synthesizes placeholder nodes while streaming | While A2UI Express streams `GraphView`, partial `nodes`/`edges` arrays arrive mid-flight. Graceful filtering plus a `Blueprint` slot height (`GraphView: 360`) and skeleton/empty state prevents runtime crashes or layout jump. |
| **Relation to `DependencyGraph`** | Keep `code-analyzer`'s `DependencyGraph` unchanged in this change | Preserves backward compatibility with existing Code Analyzer prompts, samples, and `CodeAnalyzerPlaygroundTests`. A follow-up task can optionally upgrade `DependencyGraph`'s renderer to reuse `GraphCanvas`. |

---

## Component Contract (`GraphView`)

### Zod Schema (`definitions/graphs.ts`)

```ts
const graphNode = z.object({
  id: z.string().describe("Unique node identifier referenced by edges."),
  label: z.string().describe("Primary label shown on the node."),
  subtitle: z.string().optional().describe("Short secondary detail (role, type, or metric)."),
  group: z.string().optional().describe("Cluster or category name used for color grouping and legend."),
  tone: tone.optional().describe("Semantic color override (default, positive, negative, warning, info, accent)."),
  weight: z.number().optional().describe("Relative numeric importance used to scale node size."),
  shape: z.enum(["circle", "pill", "box", "diamond"]).optional().describe("Node geometry; defaults to pill for layered/grid and circle for force/radial."),
});

const graphEdge = z.object({
  source: z.string().describe("Origin node id."),
  target: z.string().describe("Destination node id."),
  label: z.string().optional().describe("Short relationship label rendered along the edge."),
  weight: z.number().optional().describe("Relative numeric strength used to scale stroke width."),
  style: z.enum(["solid", "dashed", "dotted"]).optional().describe("Edge stroke style."),
  tone: tone.optional().describe("Semantic highlight tone for the edge."),
  bidirectional: z.boolean().optional().describe("Draw arrowheads on both ends when directed is true."),
});

export const graphDefinitions = {
  GraphView: def(
    "Charts",
    "Interactive node-and-edge graph visualization (architectures, workflows, knowledge graphs, state machines, networks). nodes [{id,label,subtitle?,group?,tone?,weight?,shape?}], edges [{source,target,label?,weight?,style?,tone?,bidirectional?}].",
    z.object({
      title: z.string().optional(),
      subtitle: z.string().optional(),
      nodes: z.array(graphNode),
      edges: z.array(graphEdge),
      layout: z.enum(["force", "layered", "radial", "grid"]).optional().describe("Layout algorithm: layered (DAGs/pipelines/architectures), force (general networks), radial (hub-and-spoke), or grid."),
      direction: z.enum(["LR", "TB", "RL", "BT"]).optional().describe("Flow direction for layered layout; defaults to LR."),
      directed: z.boolean().optional().describe("Show directional arrowheads on edges; defaults to true."),
      interactive: z.boolean().optional().describe("Enable pan, zoom, node dragging, and click-to-inspect; defaults to true."),
      highlight: z.string().optional().describe("Node id to pre-select and spotlight with its immediate neighborhood."),
      selectedNode: z.string().optional().describe("Currently selected node id; bind to a @path to read selection in actions."),
      actionLabel: z.string().optional().describe("Label for the optional action button shown in the inspector bar when onAction is bound."),
      height: z.number().optional(),
    }),
    {
      ...onAction("Fires when the user clicks the graph inspector action button."),
      writable: ["selectedNode"],
    },
  ),
};
```

### Example A2UI Express Usage

```python
arch = GraphView(
  title="Event-Driven Order Pipeline",
  subtitle="Core services and message flows",
  layout="layered",
  direction="LR",
  nodes=[
    {id: "api", label: "API Gateway", group: "Edge", shape: "pill"},
    {id: "orders", label: "Order Service", group: "Core", shape: "box"},
    {id: "bus", label: "Event Bus", group: "Infra", shape: "diamond"},
    {id: "billing", label: "Billing Worker", group: "Core", shape: "box"},
    {id: "notify", label: "Notifier", group: "Core", shape: "box"},
  ],
  edges=[
    {source: "api", target: "orders", label: "REST"},
    {source: "orders", target: "bus", label: "OrderPlaced"},
    {source: "bus", target: "billing", label: "charge"},
    {source: "bus", target: "notify", label: "email", style: "dashed"},
  ],
  highlight="orders",
)
```

---

## Implementation Plan

### Phase 1: Schema, Catalog Wiring & LLM Design Rules

- [x] Create [graphs.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/definitions/graphs.ts) (React-free module) exporting `graphDefinitions` with `GraphView` indented at 2 spaces (`  GraphView: def(...)`) so [source.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/components/docs/source.ts) slices the definition cleanly for the docs page.
- [x] Update [definitions/index.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/definitions/index.ts) to import and spread `graphDefinitions`.
- [x] Update [code-analyzer/definitions.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/code-analyzer/definitions.ts) to import and spread `graphDefinitions` alongside `chartDefinitions`.
- [x] Update [instructions.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/instructions.ts) to add `GraphView` guidance to `DESIGN_RULES`:
  - Route architectures, workflows, state machines, knowledge graphs, and networks to `GraphView` (use `SankeyChart` for weighted volume flows, `Timeline` for linear sequences).
  - Recommend `layered` for DAGs/pipelines/hierarchies, `force` for undirected/cyclic networks, and `radial` for hub-and-spoke graphs; keep graphs concise (typically 4–20 nodes) with short labels.
- [x] Update [code-analyzer/instructions.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/code-analyzer/instructions.ts) to list `GraphView` alongside `DependencyGraph` for call graphs, event flows, and conceptual architecture diagrams.

### Phase 2: Pure TypeScript Layout Engine & Interactive SVG Renderer

- [x] Create [layout.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/renderers/graph/layout.ts) (pure TypeScript, zero React/DOM dependencies):
  - `cleanGraph(rawNodes, rawEdges)`: streaming-safe sanitizer that drops incomplete objects, deduplicates node IDs (last-write-wins or first-write-wins), filters edges missing `source`/`target`, and handles unknown edge endpoints gracefully (either drops dangling edges during streaming or synthesizes implicit fallback nodes once stable).
  - Four deterministic layout algorithms returning normalized `{ nodes, edges, bounds }`:
    - **`layered`** (Sugiyama-style): cycle-breaking DFS back-edge detection, longest-path topological rank assignment, 2-pass barycenter crossing reduction per layer, and orientation mapping for `LR`, `TB`, `RL`, `BT`.
    - **`force`**: deterministic seeded initial circle placement + fixed-iteration Fruchterman-Reingold repulsion/attraction with bounding gravity and cooling schedule (guaranteed identical layout across re-renders).
    - **`radial`**: BFS concentric rings radiating from `highlight` (or highest-degree hub node), spacing disconnected components cleanly.
    - **`grid`**: compact deterministic grid ordered by group/degree.
  - Edge path geometry helper computing:
    - Boundary intersection offsets for `circle`, `pill`, `box`, and `diamond` shapes so arrowheads land cleanly on node borders without overlapping labels.
    - Curved quadratic Bézier separation for parallel edges and opposite-direction edge pairs (`A -> B` and `B -> A`).
    - Loop arc path for self-loops (`A -> A`).
- [x] Create [graph.css](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/renderers/graph/graph.css) defining light/dark graph tokens (node surface, border, edge stroke, subtle dot-grid backdrop, selected halo, dimmed opacity) using existing `--a2-*` and `--ts-chart-*` variables from [renderers.css](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/renderers/renderers.css) and [DESIGN.md](samples/Surfacekraft.A2ui.Playground/ClientApp/DESIGN.md), with `@media (prefers-reduced-motion: reduce)` handling.
- [x] Create [graph-canvas.tsx](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/renderers/graph/graph-canvas.tsx):
  - Responsive SVG viewport using `ResizeObserver` / `viewBox` auto-fit on initial mount and `Fit` button click.
  - **Controls toolbar** (compact, overlay or header-aligned): layout switcher (`Layered` / `Force` / `Radial` / `Grid`), zoom in (`+`), zoom out (`−`), fit-to-view, and reset-drag (shown when nodes have been manually dragged).
  - **Interaction (when `interactive !== false`):**
    - Pointer pan on canvas background; wheel zoom guarded by `Ctrl`/`Meta` (or toolbar buttons) so normal vertical chat scrolling is never hijacked.
    - Pointer drag on individual nodes (updates local drag offset map while keeping edges attached live).
    - Hover and click-to-select a node: spotlights the node and its 1-hop incoming/outgoing edges & neighbors while dimming unrelated nodes/edges; writes `setSelectedNode?.(node.id)` when bound.
    - Clickable group legend pills (when ≥ 2 groups exist) to highlight/filter nodes by group.
  - **Inspector strip** (bottom bar when a node is selected): displays node `label`, `subtitle`, `group` badge, in-degree / out-degree counts, connected neighbor chips (clickable to jump focus), clear-selection button, and optional `actionLabel` button wired to `props.action`.
  - **Accessibility:** `role="img"` / descriptive `aria-label` on SVG, keyboard-focusable node groups (`tabIndex={0}`, `Enter`/`Space` to select, `Escape` to clear).
  - **Empty / streaming placeholder:** matches `ChartFrame` / `MapSkeleton` styling when `nodes.length === 0`.
- [x] Update [renderers/types.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/renderers/types.ts) so `Props<K>` exposes writable setter props beyond `value` (or specifically supports `setSelectedNode?: (value: string) => void` when `"selectedNode"` is in `Out<K>`).
- [x] Create [renderers/graphs.tsx](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/renderers/graphs.tsx) exporting `graphRenderers: RendererMap<"GraphView">` with 2-space-indented `  GraphView: ({ props }) => ...` wrapped in `.a2-card.a2-enter` (clamping `height` between `220` and `680`, default `360`).
- [x] Register `graphRenderers` in [catalog.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/catalog.ts) and [code-analyzer/renderers.tsx](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/code-analyzer/renderers.tsx).
- [x] Add `GraphView: 360` to `SLOT` in [blueprint.tsx](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/renderers/blueprint.tsx) so progressive Blueprint streaming reserves an accurate frame height.
- [x] Add `GraphView` to the `CHART` regex in [recipes.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/components/build-studio/recipes.ts) so Build Studio assigns the `"chart grow"` fill recipe.

### Phase 3: Catalog Export, Docs Gallery, Samples, Starters & Prompts

- [x] Run `pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp catalog:export` to regenerate all four exported JSON catalogs:
  - [catalog.json](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/export/catalog.json)
  - [inference-catalog.json](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/export/inference-catalog.json)
  - [code-analyzer-catalog.json](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/export/code-analyzer-catalog.json)
  - [code-analyzer-inference-catalog.json](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/export/code-analyzer-inference-catalog.json)
- [x] Create [samples/graphs.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/samples/graphs.ts) with a polished, realistic `GraphView` sample (`wide: true`, 7–9 grouped nodes, labeled directed + dashed edges, pre-highlighted focal node) and wire it into [samples/index.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/samples/index.ts).
- [x] Update [tile-sizes.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/components/docs/tile-sizes.ts) `TILE_LAYOUT.Charts` to include `["GraphView", "l"]` and keep exact 4-column flush rows (6 rows = 24 cells):
  - Rows 1–2: `["GraphView", "l"]`, `["CandlestickChart", "l"]` (`2x2 + 2x2 = 8`)
  - Row 3: `["Heatmap", "w"]`, `["SankeyChart", "w"]` (`2 + 2 = 4`)
  - Row 4: `["LineChart", "w"]`, `["AreaChart", "w"]` (`2 + 2 = 4`)
  - Row 5: `["Treemap", "w"]`, `["BarChart", "s"]`, `["PieChart", "s"]` (`2 + 1 + 1 = 4`)
  - Row 6: `["ScatterChart", "s"]`, `["RadarChart", "s"]`, `["Sparkline", "s"]`, `["Gauge", "s"]` (`1 + 1 + 1 + 1 = 4`)
- [x] Add prop hints (`nodes`, `edges`, `layout`, `direction`, `directed`, `interactive`, `selectedNode`, `actionLabel`) to `PROP_HINTS` in [components/[name]/page.tsx](samples/Surfacekraft.A2ui.Playground/ClientApp/src/app/components/%5Bname%5D/page.tsx) as fallback documentation for the `/components/GraphView` props table.
- [x] Add a `GraphView` showcase prompt (e.g., *"Microservices Architecture & Failure Topology"* under `"Data Viz & Dashboards"`) in [example-prompts.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/lib/example-prompts.ts).
- [x] Add a `GraphView` starter surface (e.g., `"Architecture graph"`) to [json-starters.ts](samples/Surfacekraft.A2ui.Playground/ClientApp/src/components/playground/json-starters.ts) so users can inspect and live-edit graph JSON without an LLM configured.

### Phase 4: .NET Backend, SourceGenerator, Documentation & Tests

- [x] Update [CatalogService.cs](samples/Surfacekraft.A2ui.Playground/Catalogs/CatalogService.cs) `BuildCatalogInspection` descriptions so primitive counts reflect the new total (or derive them dynamically from `Playground.TransportCatalog.Components.Count` so future component additions cannot drift).
- [x] Update [samples/Surfacekraft.A2ui.Playground/README.md](samples/Surfacekraft.A2ui.Playground/README.md) with the updated catalog primitive counts and the new `GraphView` showcase prompt.
- [x] Add unit tests for the pure TypeScript graph engine (`samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/catalog/renderers/graph/layout.test.ts`, runnable with `node --import tsx --test` or `tsx --test`):
  - Streaming resilience (`cleanGraph` drops partial/invalid nodes & dangling edges, deduplicates IDs).
  - Cycle handling in `layered` layout (terminates cleanly, assigns valid ranks to every node).
  - Determinism of `force`, `layered`, `radial`, and `grid` layouts (identical inputs produce finite, non-overlapping coordinates).
  - Edge path geometry for parallel edges, opposite-direction pairs, and self-loops.
- [x] Update and expand .NET test suites:
  - [CopilotKitPlaygroundCatalogTests.cs](tests/Surfacekraft.A2ui.AgentSdk.Tests/Schema/CopilotKitPlaygroundCatalogTests.cs): update component count (`121` → `122`), assert `"GraphView"` is present, and add an Express + DirectJson round-trip test for a `GraphView` surface (including `nodes`, `edges`, `layout`, `direction`, `selectedNode` `@path` binding, and `onAction`).
  - [PlaygroundBackendTests.cs](tests/Surfacekraft.A2ui.Playground.Tests/PlaygroundBackendTests.cs): update inspection counts (`123` → `124` inference, `121` → `122` transport) and verify `/api/express` decompilation and `/api/csharp` formatting of a `GraphView` surface.
  - [CodeAnalyzerPlaygroundTests.cs](tests/Surfacekraft.A2ui.Playground.Tests/CodeAnalyzerPlaygroundTests.cs): update inspection count (`123` → `124` when `GraphView` is included in `code-analyzer/v1`).
  - [GeneratedCatalogRoundTripTests.cs](tests/Surfacekraft.A2ui.SourceGenerator.Tests/GeneratedCatalogRoundTripTests.cs): update `ComponentNames.Should().HaveCount(122)`, build a `Playground.PlaygroundCatalog.GraphView(...)` surface using generated strongly-typed node/edge models and enums, validate via `A2uiValidator`, decompile to Express, re-parse, and round-trip via `PlaygroundCatalog.FromJson`.

---

## Verification Plan

1. **Frontend catalog export, layout unit tests, typecheck & static build:**
   ```powershell
   pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp catalog:export
   pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp exec tsx --test src/a2ui/catalog/renderers/graph/layout.test.ts
   pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp typecheck
   pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp build:static
   ```
   Expect: All four catalog JSON files regenerate cleanly (`122` playground primitives, `117` code-analyzer primitives); all layout unit tests pass; `tsc --noEmit` reports 0 errors; `next build` static export succeeds including `/components` and `/components/GraphView`.

2. **Full .NET solution build & test suite (including Roslyn SourceGenerator & `CodebaseConventionTests`):**
   ```powershell
   dotnet build Surfacekraft.slnx -c Release -p:VerifyGliderTool=false
   dotnet test Surfacekraft.slnx -c Release --no-build
   ```
   Expect: Zero warnings/errors across all `src/`, `samples/`, and `tests/` projects; `Surfacekraft.A2ui.SourceGenerator` emits valid C# models/builders for `GraphView`; all unit, conformance, SourceGenerator, and Playground tests pass.

3. **Visual & interactive browser check:**
   - Open `/components/GraphView` and `/components#charts` in the Playground:
     - Verify the bento tile closes flush in the 4-column grid with no clipping or ragged row.
     - Verify **Preview**, **Express**, **Definition**, and **Renderer** tabs render cleanly.
     - Switch Light ↔ Dark theme and switch across all 4 design systems (`A2UI`, `shadcn/ui`, `Material 3`, `BYOC`).
     - Test pan, zoom (`+`/`−`/`Fit`), node drag + reset, layout switching (`Layered` / `Force` / `Radial` / `Grid`), group legend highlight, click-to-inspect neighborhood spotlight, and keyboard focus (`Tab` + `Enter`).
   - Open the Playground JSON editor and load the `GraphView` starter to verify live editing and the **Express** and **C#** tabs.

---

## Decisions to Confirm Before Implementation

1. **Catalog scope:** Include `GraphView` in **both** `playground/v1` and `code-analyzer/v1` (recommended, since `code-analyzer` already inherits all `Charts`), or restrict it to `playground/v1` only?
2. **Layout engine:** Proceed with the **zero-dependency pure TypeScript + SVG** layout engine (recommended for deterministic streaming, zero bundle overhead, and native 4-design-system theming), or adopt an external library such as `@xyflow/react` + `@dagrejs/dagre`?
3. **Code Analyzer `DependencyGraph`:** Leave `DependencyGraph` untouched for now (recommended), or also refactor `DependencyGraph` in a follow-up step to render via the new `GraphCanvas`?
