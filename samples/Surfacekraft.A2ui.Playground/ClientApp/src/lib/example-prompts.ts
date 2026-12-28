import {
  Activity,
  AppWindow,
  Calculator,
  CandlestickChart,
  ChartColumn,
  ChefHat,
  Compass,
  FileWarning,
  FlaskConical,
  Gauge,
  GraduationCap,
  Headphones,
  HeartPulse,
  Layers,
  MapPin,
  Network,
  Plane,
  Plug,
  Scale,
  ShieldAlert,
  SlidersHorizontal,
  Sparkles,
  Wallet,
} from "lucide-react";
import type { LucideIcon } from "lucide-react";
import type { CatalogChoiceId, Rail } from "@/components/app/providers";
import type { McpRegistrySnapshot } from "@/lib/mcp-api";

export type PromptTag = "macro" | "follow-up";

export type ExamplePromptCategory =
  | "Quick Starters"
  | "Data Viz & Dashboards"
  | "Interactive Apps & Tools"
  | "Maps, Travel & Lifestyle"
  | "Stress-Testing & Follow-Up"
  | "Code Analyzer (.NET)"
  | "MCP Apps (ui://)"
  | "Intelligent UI Sandboxes"
  | "Auto-Routed Showcase";

export interface ExamplePrompt {
  id: string;
  title: string;
  prompt: string;
  category: ExamplePromptCategory;
  Icon: LucideIcon;
  hint?: string;
  tag?: PromptTag;
  starter?: boolean;
  /** Which catalog this prompt targets; defaults to `"playground"`. */
  catalog?: CatalogChoiceId | "both";
}

export const EXAMPLE_PROMPT_CATEGORIES: ExamplePromptCategory[] = [
  "Quick Starters",
  "Data Viz & Dashboards",
  "Interactive Apps & Tools",
  "Maps, Travel & Lifestyle",
  "Stress-Testing & Follow-Up",
  "Code Analyzer (.NET)",
  "MCP Apps (ui://)",
  "Intelligent UI Sandboxes",
  "Auto-Routed Showcase",
];

/**
 * Built-in starter prompts plus the full set of showcase prompts from
 * `samples/Surfacekraft.A2ui.Playground/README.md` ("Example Prompts") and Code Analyzer (.NET) starters.
 */
export const EXAMPLE_PROMPTS: ExamplePrompt[] = [
  {
    id: "q3-sales",
    title: "Q3 sales by region as a dashboard",
    prompt: "Q3 sales by region as a dashboard",
    category: "Quick Starters",
    Icon: ChartColumn,
    starter: true,
  },
  {
    id: "compare-flights",
    title: "Compare three flights from SFO to JFK on Friday",
    prompt: "Compare three flights from SFO to JFK on Friday",
    category: "Quick Starters",
    Icon: Plane,
    hint: "FlightCard macro",
    tag: "macro",
    starter: true,
  },
  {
    id: "compare-headphones",
    title: "Compare three noise-cancelling headphones",
    prompt: "Compare three noise-cancelling headphones",
    category: "Quick Starters",
    Icon: Headphones,
    hint: "ProductCard macro",
    tag: "macro",
    starter: true,
  },
  {
    id: "tokyo-quick",
    title: "Plan a 3-day Tokyo trip with a map",
    prompt: "Plan a 3-day Tokyo trip with a map",
    category: "Quick Starters",
    Icon: MapPin,
    starter: true,
  },
  {
    id: "cloud-cost-quick",
    title: "Interactive cloud cost calculator form",
    prompt: "Interactive cloud cost calculator form",
    category: "Quick Starters",
    Icon: Calculator,
  },

  // Data Viz & Dashboards
  {
    id: "incident-war-room",
    title: "Cloud Incident War Room",
    prompt:
      'Build a live Kubernetes production incident war room dashboard for a `payments-api` latency spike: an error callout banner with a live pulse indicator, 4 KPI stats (p99 latency, error rate, pods restarting, requests/sec), a 60-minute latency line chart, a region-by-AZ error heatmap, and an incident response timeline with a "Trigger Rollback" button.',
    category: "Data Viz & Dashboards",
    Icon: Activity,
    hint: "PulseIndicator, StatGroup, LineChart, Heatmap, Timeline, Alert",
  },
  {
    id: "personal-finance",
    title: "Personal Finance & Cash-Flow Breakdown",
    prompt:
      "Create a monthly personal finance overview with a Sankey diagram showing $8,500 net income flowing into housing, taxes, food, investments, and savings; a savings-rate gauge; a 6-month net worth area chart; and a searchable table of recent transactions plus a highlighted receipt card for a $142.80 grocery run.",
    category: "Data Viz & Dashboards",
    Icon: Wallet,
    hint: "SankeyChart, Gauge, AreaChart, ReceiptCard, DataTable",
  },
  {
    id: "trading-terminal",
    title: "Crypto / Equities Trading Terminal",
    prompt:
      "Design a compact trading desk view for NVDA, MSFT, and AAPL with live stock tickers, a 14-day OHLC candlestick chart, a portfolio allocation treemap, a risk-score radial progress meter, and an interactive Buy/Sell order form with a quantity slider and limit-price toggle.",
    category: "Data Viz & Dashboards",
    Icon: CandlestickChart,
    hint: "StockTicker, CandlestickChart, Treemap, RadialProgress, SegmentedControl, Form",
  },
  {
    id: "microservices-topology",
    title: "Microservices Architecture & Failure Topology",
    prompt:
      "Visualize a cloud e-commerce microservices architecture as an interactive layered GraphView (API Gateway, Auth, Orders, Inventory, Event Bus, Billing Worker, Notifier, Audit Ledger) with grouped nodes, labeled sync and dashed async edges, a highlighted Event Bus bottleneck, plus 3 service health KPI stats and an incident callout.",
    category: "Data Viz & Dashboards",
    Icon: Network,
    hint: "GraphView, StatGroup, Callout",
  },

  // Interactive Apps & Tools
  {
    id: "llm-cost-calculator",
    title: "Interactive Cloud Cost Calculator",
    prompt:
      "Build an interactive LLM API cost estimator where I can pick a model tier with a segmented control, adjust monthly input/output token sliders, toggle prompt caching and batch API switches, and see estimated monthly spend, cost-per-request stats, and a provider comparison bar chart.",
    category: "Interactive Apps & Tools",
    Icon: Calculator,
    hint: "Form, Slider, SegmentedControl, Switch, StatGroup, BarChart",
  },
  {
    id: "study-deck",
    title: "Spaced-Repetition Study Deck",
    prompt:
      "Create a C# & Algorithms study session card: show session progress at the top, a flippable flashcard explaining Big-O amortized complexity with a LaTeX math formula on the front and a C# `List<T>` growth code block on the back, keyboard shortcut badges (`Space` to flip, `1`–`4` to rate), and a difficulty rating control.",
    category: "Interactive Apps & Tools",
    Icon: GraduationCap,
    hint: "FlashcardFlip, Math, CodeBlock, Progress, Rating, Kbd",
  },
  {
    id: "framework-comparison",
    title: "Interactive Feature Comparison Matrix",
    prompt:
      'Build a comparison guide for .NET AI Agent frameworks (Microsoft Agent Framework, Semantic Kernel, LangChain, CrewAI) with tabs for "Overview", "Benchmarks", and "FAQ": include a feature comparison table with status badges, a 5-axis capability radar chart (Streaming, Tool Calling, Observability, Type Safety, Ecosystem), and an FAQ accordion.',
    category: "Interactive Apps & Tools",
    Icon: Scale,
    hint: "ComparisonTable, Tabs, Badge, RadarChart, Accordion",
  },

  // Maps, Travel & Lifestyle
  {
    id: "tokyo-itinerary",
    title: "Tokyo 3-Day Food & Architecture Itinerary",
    prompt:
      "Plan a 3-day Tokyo itinerary in tabbed days with a route map connecting Shibuya, Yanaka, and Tsukiji, a Tokyo weather card, a time-slotted daily agenda, and a curated place list with ratings and location cards for coffee, ramen, and museums.",
    category: "Maps, Travel & Lifestyle",
    Icon: Compass,
    hint: "RouteMap, Agenda, PlaceList, LocationCard, WeatherCard, Tabs",
  },
  {
    id: "sourdough-workbench",
    title: "Interactive Sourdough Recipe Workbench",
    prompt:
      "Create an interactive artisan sourdough bread guide with a recipe summary card, a hydration percentage slider (65%–85%) and loaf count selector, a checkable ingredients list, a fermentation timeline from autolyse to bake, and a chef's tip callout.",
    category: "Maps, Travel & Lifestyle",
    Icon: ChefHat,
    hint: "RecipeCard, Slider, CheckBox, Timeline, Callout, TagList",
  },

  // Stress-Testing & Follow-Up
  {
    id: "dense-analytics-report",
    title: "Multi-Surface Dense Analytics Report",
    prompt:
      "Build a comprehensive SaaS Q3 board deck with 4 tabs: Executive Summary (KPI stat group + revenue area chart + cohort heatmap), Sales Funnel (Sankey chart + deal stage bar chart), Product Health (NPS gauge + feature usage scatter plot + top accounts data table), and Risks & Next Steps (callouts + timeline + follow-up action chips).",
    category: "Stress-Testing & Follow-Up",
    Icon: Layers,
    hint: "4-tab dense board deck for progressive Blueprint streaming",
  },
  {
    id: "follow-up-mutation",
    title: "Follow-Up Mutation Test",
    prompt:
      "Add a dark-mode alert callout at the top summarizing the key takeaway, convert the main table into a compact key-value summary, and add 3 follow-up suggestion chips at the bottom.",
    category: "Stress-Testing & Follow-Up",
    Icon: Sparkles,
    hint: "Run right after another prompt to test incremental updates",
    tag: "follow-up",
    catalog: "both",
  },

  // Code Analyzer (.NET)
  {
    id: "analyzer-health",
    title: "Codebase health & project footprint",
    prompt:
      "Give me a codebase health dashboard across all projects: complexity hotspots, unused symbols, analyzer warnings, and a Treemap of project size plus a complexity vs lines-of-code scatter chart",
    category: "Code Analyzer (.NET)",
    Icon: HeartPulse,
    hint: "ProjectHealthCard + Treemap + ScatterChart",
    tag: "macro",
    starter: true,
    catalog: "code-analyzer",
  },
  {
    id: "analyzer-diagnostics",
    title: "Diagnostic matrix & rule hotspots",
    prompt:
      "Analyze compiler and analyzer diagnostics across the solution, show a project-by-severity or rule Heatmap, KPI stats, and the top diagnostic findings",
    category: "Code Analyzer (.NET)",
    Icon: FileWarning,
    hint: "diagnostic_hotspots + get_diagnostics -> Heatmap + DiagnosticList",
    starter: true,
    catalog: "code-analyzer",
  },
  {
    id: "analyzer-packages",
    title: "NuGet package drift & unused references",
    prompt:
      "Audit NuGet package version drift across projects, list consolidation candidates with PackageDriftCard, and check for unused project references",
    category: "Code Analyzer (.NET)",
    Icon: Plug,
    hint: "find_package_consolidation_candidates -> PackageDriftCard + DataTable",
    tag: "macro",
    starter: true,
    catalog: "code-analyzer",
  },
  {
    id: "analyzer-query-diff",
    title: "Semantic query builder & dry-run diff preview",
    prompt:
      "Open a SemanticQueryBuilder preloaded with the solution's projects so I can search symbols, and also preview a dry-run organize_usings or format_document diff on a file with diagnostics",
    category: "Code Analyzer (.NET)",
    Icon: FlaskConical,
    hint: "SemanticQueryBuilder + DiffPreviewCard",
    tag: "macro",
    starter: true,
    catalog: "code-analyzer",
  },
  {
    id: "analyzer-async-complexity",
    title: "Async CancellationToken audit & complexity hotspots",
    prompt:
      "Find async methods missing a CancellationToken parameter alongside the top cyclomatic complexity hotspots, ranked with ComplexityHotspot cards and a chart",
    category: "Code Analyzer (.NET)",
    Icon: Gauge,
    hint: "semantic_query + analyze_complexity -> ComplexityHotspot + BarChart",
    tag: "macro",
    catalog: "code-analyzer",
  },
  {
    id: "analyzer-architecture",
    title: "Project graph, hierarchy & Git change impact",
    prompt:
      "Show the solution project dependency graph, check for cycles, inspect A2uiChatClient's hierarchy, and analyze Git worktree changed symbols and their change impact",
    category: "Code Analyzer (.NET)",
    Icon: Network,
    hint: "get_project_graph + get_type_hierarchy + changed_symbols + analyze_change_impact",
    catalog: "code-analyzer",
  },
];

export const INTELLIGENT_UI_PROMPTS: ExamplePrompt[] = [
  {
    id: "iui-compound-calc",
    title: "Interactive compound interest & retirement calculator",
    prompt:
      "Build an interactive compound interest and retirement savings calculator with sliders for starting principal, monthly contribution, expected annual return, and horizon years, plus a live growth chart comparing nominal vs inflation-adjusted balances.",
    category: "Intelligent UI Sandboxes",
    Icon: Calculator,
    hint: "Live sliders, chart & scenario comparison",
    starter: true,
  },
  {
    id: "iui-orbital-mechanics",
    title: "Interactive orbital mechanics & gravity simulator",
    prompt:
      "Create an interactive 2D orbital mechanics sandbox where I can adjust launch velocity and altitude, toggle circular vs elliptical orbits, play/pause time scale, and inspect live periapsis, apoapsis, and orbital period readouts.",
    category: "Intelligent UI Sandboxes",
    Icon: Sparkles,
    hint: "Animated Canvas/SVG physics sandbox",
    starter: true,
  },
  {
    id: "iui-sorting-viz",
    title: "Interactive sorting algorithm visualizer",
    prompt:
      "Build an interactive sorting algorithm visualizer supporting Quick Sort, Merge Sort, and Insertion Sort with array-size and speed sliders, step/play/reset controls, and live comparison and swap counters.",
    category: "Intelligent UI Sandboxes",
    Icon: Activity,
    hint: "Step-by-step Quick, Merge & Insertion sort",
    starter: true,
  },
  {
    id: "iui-contrast-lab",
    title: "Interactive WCAG color contrast & palette lab",
    prompt:
      "Create an interactive WCAG 2.2 color contrast laboratory where I can adjust foreground and background hex or HSL sliders, see live AA and AAA pass/fail badges for normal and large text, and preview sample buttons and cards.",
    category: "Intelligent UI Sandboxes",
    Icon: SlidersHorizontal,
    hint: "Live AA/AAA ratio checker & swatches",
    starter: true,
  },
  {
    id: "iui-regex-lab",
    title: "Interactive regex tester & match highlighter",
    prompt:
      "Build an interactive regular expression tester with pattern and flags inputs, live match and capture-group highlighting inside sample text, and preset patterns for emails, ISO dates, and semantic versions.",
    category: "Intelligent UI Sandboxes",
    Icon: FlaskConical,
    hint: "Live match highlighting & capture groups",
  },
  {
    id: "iui-fourier-synth",
    title: "Interactive Fourier series wave visualizer",
    prompt:
      "Create an interactive Fourier series visualizer where I can switch between square, sawtooth, and triangle waves, slide the number of harmonics (1 to 15), and watch the summed waveform converge in real time.",
    category: "Intelligent UI Sandboxes",
    Icon: Gauge,
    hint: "Real-time harmonic synthesis on Canvas",
  },
];

export const DEFAULT_MCP_APP_PROMPTS: ExamplePrompt[] = [
  {
    id: "mcp-flags-prod",
    title: "Show the feature flags in prod",
    prompt: "Show the feature flags in prod",
    category: "MCP Apps (ui://)",
    Icon: SlidersHorizontal,
    hint: "Opens ui://demo/feature-flags.html",
    starter: true,
  },
  {
    id: "mcp-flags-staging",
    title: "Inspect feature flag rollouts in staging",
    prompt: "List the feature flags in staging so I can adjust rollout percentages",
    category: "MCP Apps (ui://)",
    Icon: Activity,
    hint: "list_flags(environment='staging')",
    starter: true,
  },
  {
    id: "mcp-flags-ramp",
    title: "Ramp checkout_v2 to 50% in prod",
    prompt:
      "Show the prod feature flags and ramp checkout_v2 to 50% rollout",
    category: "MCP Apps (ui://)",
    Icon: ShieldAlert,
    hint: "Feature Flag Console + write/destructive gating",
    starter: true,
  },
  {
    id: "mcp-flags-audit",
    title: "Open prod flags to inspect audit logs",
    prompt:
      "Open the Feature Flag Console for prod so I can filter active flags and review audit trails",
    category: "MCP Apps (ui://)",
    Icon: FileWarning,
    hint: "Interactive tools/call + resources/read audit logs",
    starter: true,
  },
];

export const AUTO_RAIL_PROMPTS: ExamplePrompt[] = [
  {
    id: "auto-a2ui-sales",
    title: "Q3 sales by region as a dashboard",
    prompt: "Q3 sales by region as a dashboard",
    category: "Auto-Routed Showcase",
    Icon: ChartColumn,
    hint: "Routes to A2UI structured dashboard",
    starter: true,
  },
  {
    id: "auto-mcp-flags",
    title: "Show the feature flags in prod",
    prompt: "Show the feature flags in prod",
    category: "Auto-Routed Showcase",
    Icon: SlidersHorizontal,
    hint: "Routes to Feature Flag Console MCP App (ui://)",
    starter: true,
  },
  {
    id: "auto-iui-pendulum",
    title: "Build an interactive physics pendulum simulator",
    prompt:
      "Build an interactive pendulum physics simulator with length, gravity, and damping sliders plus a live angle vs time graph.",
    category: "Auto-Routed Showcase",
    Icon: Sparkles,
    hint: "Routes to Intelligent UI HTML/JS sandbox",
    starter: true,
  },
  {
    id: "auto-text-compare",
    title: "Compare A2UI, Intelligent UI, and MCP Apps",
    prompt:
      "Compare when to use A2UI, Intelligent UI, and MCP Apps in 3 concise bullet points.",
    category: "Auto-Routed Showcase",
    Icon: Scale,
    hint: "Routes to concise plain text",
    starter: true,
  },
];

function buildMcpAppPrompts(
  mcpRegistry?: McpRegistrySnapshot | null,
): ExamplePrompt[] {
  const dynamic: ExamplePrompt[] = [];
  const seen = new Set<string>();

  for (const server of mcpRegistry?.servers ?? []) {
    if (!server.enabled || server.status !== "ready") continue;
    for (const tool of server.tools) {
      if (!tool.enabled || !tool.uiResourceUri) continue;
      if (tool.name === "list_flags") continue;
      const key = `${server.id}:${tool.name}`;
      if (seen.has(key)) continue;
      seen.add(key);
      const label = tool.title?.trim() || tool.name;
      dynamic.push({
        id: `mcp-dynamic-${server.id}-${tool.name}`,
        title: `Open ${label} (${server.name})`,
        prompt: `Use ${tool.name} from ${server.name} to open the ${label} MCP App`,
        category: "MCP Apps (ui://)",
        Icon: AppWindow,
        hint: tool.uiResourceUri,
        starter: true,
      });
    }
  }

  return [...dynamic, ...DEFAULT_MCP_APP_PROMPTS];
}

function matchesCatalog(p: ExamplePrompt, catalogId: CatalogChoiceId): boolean {
  if (p.catalog === "both") return true;
  return (p.catalog ?? "playground") === catalogId;
}

export function startersForCatalog(catalogId: CatalogChoiceId): ExamplePrompt[] {
  return EXAMPLE_PROMPTS.filter(
    (p) => p.starter && matchesCatalog(p, catalogId),
  );
}

export function startersForRail(
  rail: Rail,
  catalogId: CatalogChoiceId,
  mcpRegistry?: McpRegistrySnapshot | null,
): ExamplePrompt[] {
  if (rail === "mcp-apps") {
    return buildMcpAppPrompts(mcpRegistry).slice(0, 4);
  }
  if (rail === "intelligent-ui") {
    return INTELLIGENT_UI_PROMPTS.filter((p) => p.starter);
  }
  if (rail === "auto") {
    return AUTO_RAIL_PROMPTS;
  }
  return startersForCatalog(catalogId);
}

export function suggestionsForCatalog(
  catalogId: CatalogChoiceId,
): ExamplePrompt[] {
  return EXAMPLE_PROMPTS.filter(
    (p) => p.tag !== "follow-up" && matchesCatalog(p, catalogId),
  );
}

export function suggestionsForRail(
  rail: Rail,
  catalogId: CatalogChoiceId,
  mcpRegistry?: McpRegistrySnapshot | null,
): ExamplePrompt[] {
  if (rail === "mcp-apps") {
    return buildMcpAppPrompts(mcpRegistry);
  }
  if (rail === "intelligent-ui") {
    return INTELLIGENT_UI_PROMPTS;
  }
  if (rail === "auto") {
    return AUTO_RAIL_PROMPTS;
  }
  return suggestionsForCatalog(catalogId);
}

export function groupedPromptsForCatalog(catalogId: CatalogChoiceId): Array<{
  category: ExamplePromptCategory;
  items: ExamplePrompt[];
}> {
  return EXAMPLE_PROMPT_CATEGORIES.map((category) => ({
    category,
    items: EXAMPLE_PROMPTS.filter(
      (p) => p.category === category && matchesCatalog(p, catalogId),
    ),
  })).filter((g) => g.items.length > 0);
}

export function groupedPromptsForRail(
  rail: Rail,
  catalogId: CatalogChoiceId,
  mcpRegistry?: McpRegistrySnapshot | null,
  includeFollowUp = true,
): Array<{
  category: ExamplePromptCategory;
  items: ExamplePrompt[];
}> {
  if (rail === "mcp-apps") {
    const items = buildMcpAppPrompts(mcpRegistry);
    return items.length ? [{ category: "MCP Apps (ui://)", items }] : [];
  }
  if (rail === "intelligent-ui") {
    return [
      { category: "Intelligent UI Sandboxes", items: INTELLIGENT_UI_PROMPTS },
    ];
  }
  if (rail === "auto") {
    return [{ category: "Auto-Routed Showcase", items: AUTO_RAIL_PROMPTS }];
  }
  return groupedPromptsForCatalog(catalogId)
    .map((g) => ({
      category: g.category,
      items: includeFollowUp
        ? g.items
        : g.items.filter((p) => p.tag !== "follow-up"),
    }))
    .filter((g) => g.items.length > 0);
}

export function groupedExtraPromptsForCatalog(
  catalogId: CatalogChoiceId,
): Array<{
  category: ExamplePromptCategory;
  items: ExamplePrompt[];
}> {
  return groupedPromptsForCatalog(catalogId)
    .map((g) => ({
      category: g.category,
      items: g.items.filter((p) => !p.starter),
    }))
    .filter((g) => g.items.length > 0);
}

export function groupedExtraPromptsForRail(
  rail: Rail,
  catalogId: CatalogChoiceId,
  mcpRegistry?: McpRegistrySnapshot | null,
  includeFollowUp = true,
): Array<{
  category: ExamplePromptCategory;
  items: ExamplePrompt[];
}> {
  if (rail === "mcp-apps") {
    const all = buildMcpAppPrompts(mcpRegistry);
    const extra = all.slice(4);
    return extra.length ? [{ category: "MCP Apps (ui://)", items: extra }] : [];
  }
  if (rail === "intelligent-ui") {
    const extra = INTELLIGENT_UI_PROMPTS.filter((p) => !p.starter);
    return extra.length
      ? [{ category: "Intelligent UI Sandboxes", items: extra }]
      : [];
  }
  if (rail === "auto") {
    return [];
  }
  const grouped = groupedPromptsForRail(rail, catalogId, mcpRegistry, includeFollowUp);
  if (catalogId === "playground") {
    return grouped.filter((g) => g.category !== "Quick Starters");
  }
  return grouped
    .map((g) => ({
      category: g.category,
      items: g.items.filter((p) => !p.starter),
    }))
    .filter((g) => g.items.length > 0);
}

export const STARTERS = startersForCatalog("playground");

export const EXTRA_EXAMPLE_PROMPTS = EXAMPLE_PROMPTS.filter(
  (p) => !p.starter && matchesCatalog(p, "playground"),
);

export const SUGGESTIONS = suggestionsForCatalog("playground");

export const GROUPED_EXAMPLE_PROMPTS: Array<{
  category: ExamplePromptCategory;
  items: ExamplePrompt[];
}> = groupedPromptsForCatalog("playground");

export const GROUPED_README_PROMPTS: Array<{
  category: ExamplePromptCategory;
  items: ExamplePrompt[];
}> = GROUPED_EXAMPLE_PROMPTS.filter((g) => g.category !== "Quick Starters");
