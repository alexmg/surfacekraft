import type { DesignSystemId } from "@/design-systems/registry";

type Palette = {
  bgPrimary: string;
  bgSecondary: string;
  bgTertiary: string;
  textPrimary: string;
  textSecondary: string;
  textTertiary: string;
  borderPrimary: string;
  borderSecondary: string;
  borderTertiary: string;
  accent: string;
  onAccent: string;
  fontSans: string;
  radiusMd: string;
  radiusLg: string;
};

const LIGHT_PALETTES: Record<DesignSystemId, Palette> = {
  surfacekraft: {
    bgPrimary: "#ffffff",
    bgSecondary: "#f7f6f3",
    bgTertiary: "#efeee9",
    textPrimary: "#1a1a1a",
    textSecondary: "#63625c",
    textTertiary: "#919088",
    borderPrimary: "rgba(0, 0, 0, 0.34)",
    borderSecondary: "rgba(0, 0, 0, 0.22)",
    borderTertiary: "rgba(0, 0, 0, 0.12)",
    accent: "#2563eb",
    onAccent: "#ffffff",
    fontSans: 'system-ui, -apple-system, "Segoe UI", Roboto, sans-serif',
    radiusMd: "8px",
    radiusLg: "12px",
  },
  shadcn: {
    bgPrimary: "#ffffff",
    bgSecondary: "#f4f4f5",
    bgTertiary: "#e4e4e7",
    textPrimary: "#09090b",
    textSecondary: "#71717a",
    textTertiary: "#a1a1aa",
    borderPrimary: "#a1a1aa",
    borderSecondary: "#d4d4d8",
    borderTertiary: "#e4e4e7",
    accent: "#18181b",
    onAccent: "#fafafa",
    fontSans: 'system-ui, -apple-system, "Segoe UI", Roboto, sans-serif',
    radiusMd: "6px",
    radiusLg: "10px",
  },
  material: {
    bgPrimary: "#fef7ff",
    bgSecondary: "#f3edf7",
    bgTertiary: "#e6e0e9",
    textPrimary: "#1d1b20",
    textSecondary: "#49454f",
    textTertiary: "#79747e",
    borderPrimary: "#79747e",
    borderSecondary: "#cac4d0",
    borderTertiary: "#e7e0ec",
    accent: "#6750a4",
    onAccent: "#ffffff",
    fontSans: '"Roboto Flex", Roboto, system-ui, sans-serif',
    radiusMd: "12px",
    radiusLg: "16px",
  },
  byoc: {
    bgPrimary: "#ffffff",
    bgSecondary: "#f1f4f8",
    bgTertiary: "#e5eaf0",
    textPrimary: "#0f172a",
    textSecondary: "#475569",
    textTertiary: "#64748b",
    borderPrimary: "#94a3b8",
    borderSecondary: "#cbd5e1",
    borderTertiary: "#d9dee5",
    accent: "#0b5cff",
    onAccent: "#ffffff",
    fontSans: '"Helvetica Neue", Arial, sans-serif',
    radiusMd: "2px",
    radiusLg: "4px",
  },
};

const DARK_PALETTES: Record<DesignSystemId, Palette> = {
  surfacekraft: {
    bgPrimary: "#18181b",
    bgSecondary: "#232328",
    bgTertiary: "#2c2c33",
    textPrimary: "#f4f4f5",
    textSecondary: "#a1a1aa",
    textTertiary: "#71717a",
    borderPrimary: "rgba(255, 255, 255, 0.34)",
    borderSecondary: "rgba(255, 255, 255, 0.22)",
    borderTertiary: "rgba(255, 255, 255, 0.12)",
    accent: "#60a5fa",
    onAccent: "#09090b",
    fontSans: 'system-ui, -apple-system, "Segoe UI", Roboto, sans-serif',
    radiusMd: "8px",
    radiusLg: "12px",
  },
  shadcn: {
    bgPrimary: "#09090b",
    bgSecondary: "#18181b",
    bgTertiary: "#27272a",
    textPrimary: "#fafafa",
    textSecondary: "#a1a1aa",
    textTertiary: "#71717a",
    borderPrimary: "rgba(255, 255, 255, 0.28)",
    borderSecondary: "rgba(255, 255, 255, 0.18)",
    borderTertiary: "rgba(255, 255, 255, 0.10)",
    accent: "#fafafa",
    onAccent: "#18181b",
    fontSans: 'system-ui, -apple-system, "Segoe UI", Roboto, sans-serif',
    radiusMd: "6px",
    radiusLg: "10px",
  },
  material: {
    bgPrimary: "#141218",
    bgSecondary: "#211f26",
    bgTertiary: "#2b2930",
    textPrimary: "#e6e0e9",
    textSecondary: "#cac4d0",
    textTertiary: "#938f99",
    borderPrimary: "#938f99",
    borderSecondary: "#49454f",
    borderTertiary: "#36343b",
    accent: "#d0bcff",
    onAccent: "#381e72",
    fontSans: '"Roboto Flex", Roboto, system-ui, sans-serif',
    radiusMd: "12px",
    radiusLg: "16px",
  },
  // BYOC stays light intentionally, mirroring themes.ts
  byoc: LIGHT_PALETTES.byoc,
};

const SVG_AND_BASE_CSS = `
*, *::before, *::after { box-sizing: border-box; }
html, body {
  margin: 0;
  padding: 0;
  font-family: var(--font-sans);
  color: var(--color-text-primary);
  background: transparent;
  line-height: 1.45;
  -webkit-font-smoothing: antialiased;
}
button, input, select, textarea { font: inherit; color: inherit; }
svg text.t  { font: 400 14px var(--font-sans); fill: var(--p); }
svg text.ts { font: 400 12px var(--font-sans); fill: var(--s); }
svg text.th { font: 500 14px var(--font-sans); fill: var(--p); }
svg .box > rect, svg .box > circle, svg .box > ellipse { fill: var(--bg2); stroke: var(--b); }
svg .node { cursor: pointer; }
svg .node:hover { opacity: 0.85; }
svg .arr { stroke: var(--s); stroke-width: 1.5; fill: none; }
svg .leader { stroke: var(--t); stroke-width: 0.5; stroke-dasharray: 4 4; fill: none; }
svg .c-purple > rect, svg rect.c-purple { fill: #EEEDFE; stroke: #534AB7; }
svg .c-teal > rect, svg rect.c-teal { fill: #E1F5EE; stroke: #0F6E56; }
svg .c-coral > rect, svg rect.c-coral { fill: #FAECE7; stroke: #993C1D; }
svg .c-blue > rect, svg rect.c-blue { fill: #E6F1FB; stroke: #185FA5; }
svg .c-green > rect, svg rect.c-green { fill: #EAF3DE; stroke: #3B6D11; }
svg .c-amber > rect, svg rect.c-amber { fill: #FAEEDA; stroke: #854F0B; }
svg .c-red > rect, svg rect.c-red { fill: #FCEBEB; stroke: #A32D2D; }
svg .c-gray > rect, svg rect.c-gray { fill: #F1EFE8; stroke: #5F5E5A; }
@media (prefers-reduced-motion: reduce) {
  *, *::before, *::after { animation-duration: 0.01ms !important; transition-duration: 0.01ms !important; }
}
`;

export function buildDesignSystemSandboxCss(
  designSystemId: DesignSystemId,
  isDark: boolean,
): string {
  const p = (isDark ? DARK_PALETTES : LIGHT_PALETTES)[designSystemId] ?? LIGHT_PALETTES.surfacekraft;
  const scheme = designSystemId === "byoc" ? "light" : isDark ? "dark" : "light";

  return `:root {
  color-scheme: ${scheme};
  --color-background-primary: ${p.bgPrimary};
  --color-background-secondary: ${p.bgSecondary};
  --color-background-tertiary: ${p.bgTertiary};
  --color-background-info: ${isDark && scheme === "dark" ? "#0C447C" : "#E6F1FB"};
  --color-background-danger: ${isDark && scheme === "dark" ? "#501313" : "#FCEBEB"};
  --color-background-success: ${isDark && scheme === "dark" ? "#173404" : "#EAF3DE"};
  --color-background-warning: ${isDark && scheme === "dark" ? "#412402" : "#FAEEDA"};
  --color-text-primary: ${p.textPrimary};
  --color-text-secondary: ${p.textSecondary};
  --color-text-tertiary: ${p.textTertiary};
  --color-text-info: ${isDark && scheme === "dark" ? "#85B7EB" : "#185FA5"};
  --color-text-danger: ${isDark && scheme === "dark" ? "#F09595" : "#A32D2D"};
  --color-text-success: ${isDark && scheme === "dark" ? "#97C459" : "#3B6D11"};
  --color-text-warning: ${isDark && scheme === "dark" ? "#EF9F27" : "#854F0B"};
  --color-border-primary: ${p.borderPrimary};
  --color-border-secondary: ${p.borderSecondary};
  --color-border-tertiary: ${p.borderTertiary};
  --color-accent: ${p.accent};
  --color-on-accent: ${p.onAccent};
  --font-sans: ${p.fontSans};
  --font-serif: Georgia, "Times New Roman", serif;
  --font-mono: "SF Mono", "Fira Code", "Fira Mono", ui-monospace, monospace;
  --border-radius-md: ${p.radiusMd};
  --border-radius-lg: ${p.radiusLg};
  --border-radius-xl: 16px;
  --p: var(--color-text-primary);
  --s: var(--color-text-secondary);
  --t: var(--color-text-tertiary);
  --bg2: var(--color-background-secondary);
  --b: var(--color-border-tertiary);
}
${SVG_AND_BASE_CSS}`;
}
