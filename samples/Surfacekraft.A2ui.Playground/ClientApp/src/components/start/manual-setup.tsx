"use client";

import { useState } from "react";
import { useDesignSystem } from "@/design-systems/context";
import { CodeBlock, CommandLine } from "./code-block";
import { CATALOG_NOTE, CATALOG_SNIPPET, providerSnippet } from "./prompt";
import {
  CSHARP_SOURCEGEN,
  CSPROJ_SOURCEGEN,
  DOTNET_INSTALL,
  DOTNET_PROGRAM,
  DOTNET_SOURCEGEN_INSTALL,
  DOTNET_USER_SECRETS,
  FRONTEND_PACKAGES,
} from "./snippets";
import { Steps } from "./steps";
import { Tabs } from "./tabs";

type PM = "pnpm" | "npm" | "yarn" | "bun";

const PMS: Array<{ id: PM; add: string; dev: string }> = [
  { id: "pnpm", add: "pnpm add", dev: "pnpm dev" },
  { id: "npm", add: "npm install", dev: "npm run dev" },
  { id: "yarn", add: "yarn add", dev: "yarn dev" },
  { id: "bun", add: "bun add", dev: "bun dev" },
];

/** The steps by hand: an ASP.NET Core Surfacekraft backend + a React frontend. */
export function ManualSetup() {
  const { id } = useDesignSystem();
  const [pm, setPm] = useState<PM>("pnpm");
  const p = PMS.find((x) => x.id === pm) ?? PMS[0];
  const catalogSnippet = CATALOG_SNIPPET[id];
  const pmTabs = (
    <Tabs
      options={PMS.map((x) => ({ id: x.id, label: x.id }))}
      value={pm}
      onChange={setPm}
      label="Package manager"
      idBase="start-pm"
      className="self-start"
    />
  );

  return (
    <Steps
      start={3}
      rise={4}
      steps={[
        {
          title: "Install the Surfacekraft packages",
          help: "In your ASP.NET Core project, add the SDK, Microsoft.Extensions.AI middleware, and AG-UI hosting.",
          body: <CommandLine command={DOTNET_INSTALL} />,
        },
        {
          title: "Configure your OpenAI-compatible model",
          help: "Store OPENAI_ENDPOINT, OPENAI_MODEL, and OPENAI_API_KEY in user secrets or environment variables. Works with OpenAI, Azure OpenAI, Ollama, or any compatible endpoint.",
          body: (
            <CodeBlock
              code={DOTNET_USER_SECRETS}
              file="dotnet user-secrets"
              lang="sh"
            />
          ),
        },
        {
          title: "Wire up Program.cs",
          help: "Expose the Microsoft Agent Framework AG-UI endpoint using an exported catalog.json (downloadable from /catalog.json).",
          body: <CodeBlock code={DOTNET_PROGRAM} file="Program.cs" lang="cs" />,
        },
        {
          title: "Optional: Generate strongly-typed catalog helpers",
          help: "Install Surfacekraft.A2ui.SourceGenerator and tag catalog.json as an AdditionalFile to build type-safe UI trees directly in C#.",
          body: (
            <div className="flex flex-col gap-2.5">
              <CommandLine command={DOTNET_SOURCEGEN_INSTALL} />
              <CodeBlock
                code={CSPROJ_SOURCEGEN}
                file="MyApp.csproj"
                lang="xml"
              />
              <CodeBlock
                code={CSHARP_SOURCEGEN}
                file="SignupsCard.cs"
                lang="cs"
              />
            </div>
          ),
        },
        {
          title: "Install the React packages",
          help: "In your Next.js / React frontend, install @ag-ui/client, rxjs, and Zod, and proxy /api/agui to your ASP.NET Core host.",
          body: (
            <div className="flex flex-col gap-2.5">
              {pmTabs}
              <div
                role="tabpanel"
                id={`start-pm-panel-${pm}`}
                aria-labelledby={`start-pm-tab-${pm}`}
              >
                <CommandLine command={`${p.add} ${FRONTEND_PACKAGES}`} />
              </div>
            </div>
          ),
        },
        ...(catalogSnippet
          ? [
              {
                title: "Register your components",
                help: CATALOG_NOTE[id],
                body: <CodeBlock code={catalogSnippet} file="app/catalog.tsx" />,
              },
            ]
          : []),
        {
          title: "Add the chat to a page",
          help:
            id === "surfacekraft" ? (
              <>
                The standard catalog comes straight from{" "}
                <code className="font-mono text-[13px]">@/a2ui/standard</code>,
                so there is no catalog file to write.
              </>
            ) : (
              <>
                The provider gets your catalog from{" "}
                <code className="font-mono text-[13px]">app/catalog.tsx</code>.
              </>
            ),
          body: <CodeBlock code={providerSnippet(id)} file="app/page.tsx" />,
        },
        {
          title: "Run it",
          help: (
            <>
              Start the .NET host (
              <code className="font-mono text-[13px]">dotnet run</code>) and
              frontend dev server, then ask for &ldquo;a dashboard of this
              week&apos;s signups&rdquo;.
            </>
          ),
          body: <CommandLine command={`dotnet run & ${p.dev}`} />,
        },
      ]}
    />
  );
}
