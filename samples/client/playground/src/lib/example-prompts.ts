import {
  Activity,
  Calculator,
  CandlestickChart,
  ChartColumn,
  ChefHat,
  Compass,
  GraduationCap,
  Headphones,
  Layers,
  MapPin,
  Plane,
  Scale,
  Sparkles,
  Wallet,
} from "lucide-react";
import type { LucideIcon } from "lucide-react";

export type PromptTag = "macro" | "follow-up";

export type ExamplePromptCategory =
  | "Quick Starters"
  | "Data Viz & Dashboards"
  | "Interactive Apps & Tools"
  | "Maps, Travel & Lifestyle"
  | "Stress-Testing & Follow-Up";

export interface ExamplePrompt {
  id: string;
  title: string;
  prompt: string;
  category: ExamplePromptCategory;
  Icon: LucideIcon;
  hint?: string;
  tag?: PromptTag;
  starter?: boolean;
}

export const EXAMPLE_PROMPT_CATEGORIES: ExamplePromptCategory[] = [
  "Quick Starters",
  "Data Viz & Dashboards",
  "Interactive Apps & Tools",
  "Maps, Travel & Lifestyle",
  "Stress-Testing & Follow-Up",
];

/**
 * Built-in starter prompts plus the full set of showcase prompts from
 * `samples/agent/a2ui_playground/README.md` ("Example Prompts").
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
  },
];

export const STARTERS = EXAMPLE_PROMPTS.filter((p) => p.starter);

export const EXTRA_EXAMPLE_PROMPTS = EXAMPLE_PROMPTS.filter((p) => !p.starter);

export const SUGGESTIONS = EXAMPLE_PROMPTS.filter((p) => p.tag !== "follow-up");

export const GROUPED_EXAMPLE_PROMPTS: Array<{
  category: ExamplePromptCategory;
  items: ExamplePrompt[];
}> = EXAMPLE_PROMPT_CATEGORIES.map((category) => ({
  category,
  items: EXAMPLE_PROMPTS.filter((p) => p.category === category),
})).filter((g) => g.items.length > 0);

export const GROUPED_README_PROMPTS: Array<{
  category: ExamplePromptCategory;
  items: ExamplePrompt[];
}> = GROUPED_EXAMPLE_PROMPTS.filter((g) => g.category !== "Quick Starters");
