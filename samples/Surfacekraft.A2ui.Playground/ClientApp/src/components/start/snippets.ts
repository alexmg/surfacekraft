/**
 * The code shown on /start and in the setup prompt. Snippets target pure
 * AG-UI (`Surfacekraft.A2ui.Hosting.AgUi` + `@ag-ui/client`) and the first-party
 * A2UI v1.0 engine (`@/lib/a2ui-engine` + `@/a2ui/standard`).
 */

/** Frontend React packages to install, for any Node package manager's add command. */
export const FRONTEND_PACKAGES = "@ag-ui/client rxjs zod@3.25.76";

/** Core .NET NuGet packages for building and hosting an A2UI agent. */
export const DOTNET_PACKAGES = [
  "Surfacekraft.A2ui.AgentSdk",
  "Surfacekraft.A2ui.Extensions.AI",
  "Surfacekraft.A2ui.Hosting.AgUi",
] as const;

export const DOTNET_INSTALL = DOTNET_PACKAGES.map(
  (pkg) => `dotnet add package ${pkg} --prerelease`,
).join(" && ");

/** Optional Roslyn source generator for strongly-typed catalog helpers. */
export const DOTNET_SOURCEGEN_INSTALL = "dotnet add package Surfacekraft.A2ui.SourceGenerator --prerelease";

export const DOTNET_USER_SECRETS = `dotnet user-secrets set "OPENAI_ENDPOINT" "https://api.openai.com/v1"
dotnet user-secrets set "OPENAI_MODEL" "gpt-4o-mini"
dotnet user-secrets set "OPENAI_API_KEY" "<your-key>"`;

export const DOTNET_PROGRAM = `using System.ClientModel;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using OpenAI;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddA2uiAguiHosting();

// 1. Configure your Microsoft.Extensions.AI IChatClient
builder.Services.AddSingleton<IChatClient>(_ =>
    new OpenAIClient(
        new ApiKeyCredential(builder.Configuration["OPENAI_API_KEY"]!),
        new OpenAIClientOptions { Endpoint = new Uri(builder.Configuration["OPENAI_ENDPOINT"]!) })
        .GetChatClient(builder.Configuration["OPENAI_MODEL"]!)
        .AsIChatClient());

// 2. Load an A2UI catalog and register the AG-UI agent
var rawCatalog = new FileSystemCatalogProvider("catalog.json").Load();
var catalogConfig = new CatalogConfig(rawCatalog);
var generator = new A2uiGenerator([catalogConfig]);

builder.Services.AddSingleton(sp => new A2uiAguiAgent(
    sp.GetRequiredService<IChatClient>(),
    new A2uiAguiAgentOptions
    {
        Catalog = catalogConfig.TransformedCatalog,
        ChatClientOptions = new A2uiChatClientOptions { Generator = generator },
    },
    sp.GetRequiredService<ActiveRunRegistry>(),
    sp.GetRequiredService<ILoggerFactory>()));

var app = builder.Build();

// 3. Expose the Microsoft Agent Framework AG-UI endpoint for the React frontend
app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run");
app.MapAGUIServer(
    "/api/agui/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());

app.Run();`;

export const CSPROJ_SOURCEGEN = `<ItemGroup>
  <AdditionalFiles Include="catalog.json"
                   A2uiCatalog="true"
                   A2uiNamespace="MyApp.A2UI"
                   A2uiClassName="AppCatalog" />
</ItemGroup>`;

export const CSHARP_SOURCEGEN = `using MyApp.A2UI;

var root = AppCatalog.Column(
    AppCatalog.Heading("Weekly signups"),
    AppCatalog.Row(
        AppCatalog.Stat("Signups", AppCatalog.Path("/metrics/signups")),
        AppCatalog.Stat("Delta", AppCatalog.Literal("+14%"))));

var messages = AppCatalog.BuildSurfaceMessages("signups-card", root);`;

export const CATALOG = `"use client";
import { createA2uiCatalog } from "@/lib/a2ui-engine";
import { standardUI } from "@/a2ui/standard";
import { z } from "zod";

const weatherProps = z.object({
  city: z.string(),
  tempC: z.number(),
  summary: z.string().optional(),
});

function WeatherCard({ city, tempC, summary }: z.infer<typeof weatherProps>) {
  return (
    <div className="rounded-xl border p-4">
      <p className="text-sm opacity-70">{city}</p>
      <p className="text-3xl font-semibold">{tempC}°C</p>
      {summary ? <p className="text-sm">{summary}</p> : null}
    </div>
  );
}

export const ui = createA2uiCatalog({
  id: "acme/app@1",
  extends: [standardUI], // the 69 standard components: Column, Card, Text, Button...
  components: {
    WeatherCard: {
      component: WeatherCard,
      description: "Current weather for one city.",
      props: weatherProps,
    },
  },
});`;

export const PROVIDER = `"use client";
import { AguiProvider } from "@/lib/agui-client";
import { A2uiSurfaceRuntimeProvider, a2uiSurfaceRenderer } from "@/lib/a2ui-engine";
import { Chat } from "@/components/chat";
import { ui } from "./catalog";

const renderActivityMessages = [a2uiSurfaceRenderer];

export default function Page() {
  return (
    <AguiProvider runtimeUrl="/api/agui" renderActivityMessages={renderActivityMessages}>
      <A2uiSurfaceRuntimeProvider ui={ui}>
        <Chat />
      </A2uiSurfaceRuntimeProvider>
    </AguiProvider>
  );
}`;

/** The provider with the standard catalog as it ships: no catalog file of your own. */
export const PROVIDER_STANDARD = `"use client";
import { AguiProvider } from "@/lib/agui-client";
import { A2uiSurfaceRuntimeProvider, a2uiSurfaceRenderer } from "@/lib/a2ui-engine";
import { standardUI } from "@/a2ui/standard";
import { Chat } from "@/components/chat";

const renderActivityMessages = [a2uiSurfaceRenderer];

export default function Page() {
  return (
    <AguiProvider runtimeUrl="/api/agui" renderActivityMessages={renderActivityMessages}>
      <A2uiSurfaceRuntimeProvider ui={standardUI}>
        <Chat />
      </A2uiSurfaceRuntimeProvider>
    </AguiProvider>
  );
}`;

/** The standard Button's behaviour, shared by the Button overrides below. */
const STANDARD_BUTTON = `// Everything the standard Button does besides drawing, so a replacement behaves the same.
function useStandardButton(p: Props) {
  const label = p.children ?? p.child ?? p.label ?? p.text;
  // A failed check of severity "error" holds the Button back, as the standard one does.
  const blocked = (p.checks ?? []).some(({ condition: c }: Props) =>
    c === false ||
    (c && typeof c === "object" && !c.valid && (c.severity ?? "error") === "error"),
  );
  return {
    label,
    // An icon-only Button still needs a name.
    name: !label && p.icon ? String(p.icon) : undefined,
    disabled: Boolean(p.disabled || p.loading || blocked),
    onClick: (e: MouseEvent<HTMLButtonElement>) => {
      // In order: a Form submits; a link opens; a copy copies; anything else reaches the agent.
      if (p.submit && e.currentTarget.form) return;
      const href = String(p.href ?? "").trim();
      if (href) {
        if (/^(https?:|mailto:)/i.test(href))
          window.open(href, "_blank", "noopener,noreferrer");
        return;
      }
      if (p.copy) return void navigator.clipboard?.writeText(String(p.copy));
      p.onClick?.({});
    },
  };
}`;

/** app/catalog.tsx for shadcn/ui: the standard catalog with its Button, Badge and Divider drawn by shadcn. */
export const CATALOG_SHADCN = `"use client";
import type { MouseEvent } from "react";
import { createA2uiCatalog, useA2uiAccessibility } from "@/lib/a2ui-engine";
import { standardUI } from "@/a2ui/standard";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Separator } from "@/components/ui/separator";

// Each wrapper takes the props of the standard component it replaces.
type Props = Record<string, any>;

${STANDARD_BUTTON}

function ShadcnButton(p: Props) {
  const a11y = useA2uiAccessibility();
  const b = useStandardButton(p);
  const solid = p.variant === "primary" || p.variant === "solid";
  return (
    <Button
      {...a11y}
      aria-label={a11y["aria-label"] ?? b.name}
      type={p.submit ? "submit" : "button"}
      disabled={b.disabled}
      variant={solid ? "default" : "outline"}
      onClick={b.onClick}
    >
      {b.label}
    </Button>
  );
}

function ShadcnBadge(p: Props) {
  const a11y = useA2uiAccessibility();
  return (
    <Badge {...a11y} variant={p.variant === "outline" ? "outline" : "secondary"}>
      {p.label}
    </Badge>
  );
}

export const ui = createA2uiCatalog({
  id: "my-app/a2ui@1",
  extends: [standardUI],
  overrides: {
    Button: { component: ShadcnButton },
    Badge: { component: ShadcnBadge },
    Divider: { component: () => <Separator /> },
  },
  components: {},
});`;

/** app/catalog.tsx for Material 3: the standard catalog with its Button and Divider drawn by Material 3 Expressive. */
export const CATALOG_MATERIAL = `"use client";
import type { MouseEvent } from "react";
import "@language-lit/material3-expressive/styles.css";
import { createA2uiCatalog, useA2uiAccessibility } from "@/lib/a2ui-engine";
import { standardUI } from "@/a2ui/standard";
import { Button, Divider } from "@language-lit/material3-expressive";

// Each wrapper takes the props of the standard component it replaces.
type Props = Record<string, any>;

${STANDARD_BUTTON}

function MaterialButton(p: Props) {
  const a11y = useA2uiAccessibility();
  const b = useStandardButton(p);
  const solid = p.variant === "primary" || p.variant === "solid";
  return (
    <Button
      {...a11y}
      aria-label={a11y["aria-label"] ?? b.name}
      type={p.submit ? "submit" : "button"}
      disabled={b.disabled}
      variant={solid ? "filled" : "outlined"}
      onClick={b.onClick}
    >
      {b.label}
    </Button>
  );
}

export const ui = createA2uiCatalog({
  id: "my-app/a2ui@1",
  extends: [standardUI],
  overrides: {
    Button: { component: MaterialButton },
    Divider: { component: () => <Divider /> },
  },
  components: {},
});`;
