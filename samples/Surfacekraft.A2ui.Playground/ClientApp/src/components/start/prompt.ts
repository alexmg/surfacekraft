/**
 * The Get started prompt: one block a visitor pastes into a coding agent (Claude Code, Codex, Cursor,
 * Antigravity CLI, OpenCode, Hermes) to add Surfacekraft to their app, written for the design system
 * they picked. It carries the same snippets shown in ManualSetup (`./snippets.ts`).
 */
import type { DesignSystemId } from "@/design-systems/registry";
import { DOCS_URL } from "./links";
import {
  CATALOG,
  CSHARP_SOURCEGEN,
  CSPROJ_SOURCEGEN,
  DOTNET_INSTALL,
  DOTNET_PROGRAM,
  DOTNET_SOURCEGEN_INSTALL,
  FRONTEND_PACKAGES,
  CATALOG_MATERIAL,
  CATALOG_SHADCN,
  PROVIDER,
  PROVIDER_STANDARD,
} from "./snippets";

/** app/catalog.tsx when you set A2UI up by hand. The standard catalog needs none: the page imports it. */
export const CATALOG_SNIPPET: Record<DesignSystemId, string | null> = {
  surfacekraft: null,
  shadcn: CATALOG_SHADCN,
  material: CATALOG_MATERIAL,
  byoc: CATALOG,
};

/** The page with the provider: the standard catalog straight from `@/a2ui/standard`, or your app/catalog.tsx. */
export const providerSnippet = (ds: DesignSystemId) =>
  ds === "surfacekraft" ? PROVIDER_STANDARD : PROVIDER;

/** What the catalog step says for each design system, in one line. */
export const CATALOG_NOTE: Record<DesignSystemId, string> = {
  surfacekraft: "",
  shadcn:
    "The standard catalog, with its Button, Badge and Divider drawn by your shadcn/ui components. Add them first: npx shadcn@latest add badge button separator.",
  material:
    "The standard catalog, with its Button and Divider drawn by Material 3 Expressive. Install it first: npm install @language-lit/material3-expressive.",
  byoc: "Give each component a Zod schema and a line on when to use it.",
};

/** Where `createA2uiCatalog` and `standardUI` come from. */
const CATALOG_FILE = `Create app/catalog.tsx, starting with \`"use client";\`, \`import { createA2uiCatalog, useA2uiAccessibility } from "@/lib/a2ui-engine";\`, and \`import { standardUI } from "@/a2ui/standard";\``;

/** What a component that replaces a standard Button must keep, so a click still does what the model meant. */
const BUTTON_CONTRACT = `A replacement Button takes the standard Button's props (read every component's schema with \`exportA2uiCatalog(standardUI)\`): it shows \`children\`, \`child\` or \`label\` and its \`icon\`; it is a submit button when \`submit\` is set, so a Form still sends; it is disabled while \`disabled\`, \`loading\` or a check in \`checks\` fails with severity "error"; and on click it opens \`href\` (http, https or mailto only), else copies \`copy\`, else calls \`onClick({})\`, which is how the click reaches the agent. Spread \`useA2uiAccessibility()\` from \`@/lib/a2ui-engine\` on its root element.`;

const CATALOG_STEP: Record<DesignSystemId, string> = {
  surfacekraft: `Use the standard catalog as it ships, with no catalog file of your own: the page imports \`standardUI\` from "@/a2ui/standard" and passes it as \`ui\`. That includes Column, Row, Card, Text, Button, TextField, Table, Chart, Map and more. To match this app's look, pass a \`theme\` with the \`--a2ui-*\` CSS variables to \`A2uiSurfaceRuntimeProvider\`.`,
  shadcn: `This app should use shadcn/ui (run \`npx shadcn@latest init\` if it does not). Add the primitives the surfaces need: \`npx shadcn@latest add badge button separator\`. ${CATALOG_FILE}, then:
\`export const ui = createA2uiCatalog({ id: "<app-name>/a2ui@1", extends: [standardUI], overrides: { Button: { component: ShadcnButton }, Badge: { component: ShadcnBadge }, Divider: { component: ShadcnSeparator } }, components: {} });\`
Each override is a small wrapper around the shadcn component that takes the props of the standard component it replaces. Badge gets \`label\`, \`variant\` and \`color\`. ${BUTTON_CONTRACT} Override leaves like these, not containers: Card and the layout components keep their implementation and match shadcn through \`theme\` (map your shadcn tokens onto the \`--a2ui-*\` variables), so a surface's inputs keep their state.`,
  material: `This app should use a Material 3 React component library. If it already has one, use it; if not, install \`@language-lit/material3-expressive\` (the Material 3 Expressive components this playground draws with), import its \`styles.css\` once, after the app's global CSS (if it comes first, Tailwind's preflight outranks it and flattens its buttons), load Roboto Flex, and set \`--m3e-ref-typeface-plain\` and \`--m3e-ref-typeface-brand\` to it. ${CATALOG_FILE}, then:
\`export const ui = createA2uiCatalog({ id: "<app-name>/a2ui@1", extends: [standardUI], overrides: { Button: { component: MaterialButton }, Divider: { component: MaterialDivider } }, components: {} });\`
Each override is a small wrapper around the library's component that takes the props of the standard component it replaces. Map the standard Button's \`variant\` onto Material's emphasis: primary and solid to filled, soft to tonal, borderless and ghost to text, anything else to outlined. ${BUTTON_CONTRACT} Override leaves like these, not containers: Card and the layout components keep their implementation and match Material through \`theme\` (map Material's color roles, such as primary, surface-container and outline-variant, onto the \`--a2ui-*\` variables, with its 12, 16 and 28px corners), so a surface's inputs keep their state.`,
  byoc: `Find this project's own reusable React components that an agent should be able to compose: stat tiles, tables, charts, forms, domain cards. For each one, write a Zod schema of its props and a one-line description of when to use it. ${CATALOG_FILE}, then:
\`export const ui = createA2uiCatalog({ id: "<app-name>/a2ui@1", extends: [standardUI], components: { StatTile: { component: StatTile, props: statTileProps, description: "One metric with its change." } } });\`
Keep \`extends: [standardUI]\` so the agent can lay your components out with Column, Row and Grid. Where one of yours replaces a standard component (your Button or Badge), register it under \`overrides\` with the standard name instead of adding it to \`components\`; a name may appear in only one place. ${BUTTON_CONTRACT} Give the standard components your look with \`theme\` (the \`--a2ui-*\` variables).`,
};

/** How the prompt's first line names what draws the UI. */
const DRAWN_WITH: Record<DesignSystemId, string> = {
  surfacekraft: "built from the standard A2UI catalog",
  shadcn: "drawn with shadcn/ui components",
  material: "drawn with Material 3 components",
  byoc: "built from this app's own components",
};

export function buildPrompt(ds: DesignSystemId, origin: string): string {
  return `Add generative UI to this app with A2UI 1.0 (.NET backend + React frontend), so my agent answers with interactive UI ${DRAWN_WITH[ds]}.

The .NET backend runs an \`A2uiAguiAgent\` (using Microsoft Agent Framework, \`Surfacekraft.A2ui.AgentSdk\`, \`Surfacekraft.A2ui.Extensions.AI\`, and \`Surfacekraft.A2ui.Hosting.AgUi\`), which compiles A2UI Express or A2UI JSON and streams AG-UI events to the React frontend. Do the following, then show me what you changed.

1. In the ASP.NET Core backend project, install the Surfacekraft NuGet packages:
\`\`\`bash
${DOTNET_INSTALL}
\`\`\`

2. Configure \`OPENAI_ENDPOINT\`, \`OPENAI_MODEL\`, and \`OPENAI_API_KEY\` via \`dotnet user-secrets\` or environment variables (never hardcode keys in source files), then expose \`A2uiAguiAgent\` over an AG-UI endpoint in \`Program.cs\` using your exported \`catalog.json\`:
\`\`\`csharp
${DOTNET_PROGRAM}
\`\`\`

3. Optional, for deterministic or strongly-typed server-rendered UI in C#: install \`${DOTNET_SOURCEGEN_INSTALL}\`, register \`catalog.json\` as an \`AdditionalFiles\` entry with \`A2uiCatalog="true"\`, and compose surfaces with generated helpers:
\`\`\`xml
${CSPROJ_SOURCEGEN}
\`\`\`
\`\`\`csharp
${CSHARP_SOURCEGEN}
\`\`\`

4. In the Next.js / React frontend, install \`${FRONTEND_PACKAGES}\` and configure a rewrite/proxy so \`/api/agui/**\` reaches the ASP.NET Core backend.

5. ${CATALOG_STEP[ds]}

6. Wrap the React page in \`AguiProvider\` and \`A2uiSurfaceRuntimeProvider\`, and render surfaces with \`a2uiSurfaceRenderer\`:
\`\`\`tsx
${providerSnippet(ds)}
\`\`\`

7. Verify: run the .NET backend (\`dotnet run\`) and frontend dev server, ask the chat for "a dashboard of this week's signups", and confirm a surface renders without catalog or console errors.

References:
- A working example of this setup: ${origin}
- Its exported catalog as an A2UI 1.0 document: ${origin}/catalog.json
- Surfacekraft documentation & samples: ${DOCS_URL}
- A2UI specification: https://a2ui.org`;
}
