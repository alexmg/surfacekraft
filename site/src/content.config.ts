import { statSync } from 'node:fs';
import fs from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { defineCollection } from 'astro:content';
import { docsSchema } from '@astrojs/starlight/schema';

const REPO_URL = 'https://github.com/alexmg/surfacekraft';
const REPO_BRANCH = 'main';

const GUIDE_META: Record<
  string,
  { id: string; order: number; station: string; description: string }
> = {
  'README.md': {
    id: 'docs',
    order: 0,
    station: '00',
    description:
      'Overview of Surfacekraft: the modular .NET 10 SDK, Microsoft.Extensions.AI middleware, ASP.NET Core hosting, and Roslyn source generator for A2UI, Open Intelligent UI, and MCP Apps.',
  },
  'supported-protocols.md': {
    id: 'docs/supported-protocols',
    order: 1,
    station: '01',
    description:
      'Compare A2UI, Open Intelligent UI, and MCP Apps side by side, understand their security models and authoring trade-offs, and see how all three compose behind AG-UI.',
  },
  'getting-started.md': {
    id: 'docs/getting-started',
    order: 2,
    station: '02',
    description:
      'Install Surfacekraft packages, run a 5-minute console quickstart, connect Microsoft.Extensions.AI, and stream progressive surfaces over ASP.NET Core AG-UI.',
  },
  'concepts-and-formats.md': {
    id: 'docs/concepts-and-formats',
    order: 3,
    station: '03',
    description:
      'Understand Surfaces, flat component graphs, reactive JSON Pointer bindings, capability negotiation, and Express DSL vs DirectJson formats.',
  },
  'catalogs-and-validation.md': {
    id: 'docs/catalogs-and-validation',
    order: 4,
    station: '04',
    description:
      'Load bundled or custom catalogs, prune components, validate topologies and multi-turn RendererState, repair JSON, and author server-side macros.',
  },
  'builders-and-source-generator.md': {
    id: 'docs/builders-and-source-generator',
    order: 5,
    station: '05',
    description:
      'Construct strongly-typed v0.9 and v1.0 A2UI component trees in C# or generate Native AOT-compatible builders from catalog.json with Roslyn.',
  },
  'extensions-ai.md': {
    id: 'docs/extensions-ai',
    order: 6,
    station: '06',
    description:
      'Add UseA2ui middleware to Microsoft.Extensions.AI IChatClient pipelines with streaming compilation, corrective retries, and DirectJson fallback.',
  },
  'hosting-agui-and-copilotkit.md': {
    id: 'docs/hosting-agui-and-copilotkit',
    order: 7,
    station: '07',
    description:
      'Stream progressive ACTIVITY_SNAPSHOT and ACTIVITY_DELTA surfaces from ASP.NET Core to AG-UI and CopilotKit Runtime v2 frontends.',
  },
  'agents-a2a-and-rpc.md': {
    id: 'docs/agents-a2a-and-rpc',
    order: 10,
    station: '10',
    description:
      'Orchestrate multi-rail prompts and routers (SurfacekraftAgentBuilder, WithPresentationRouter), isolate sub-agent IDs, negotiate A2A across all three UI protocols, generate SKILL.md bundles, and handle v1.0 bidirectional RPC.',
  },
  'observability.md': {
    id: 'docs/observability',
    order: 11,
    station: '11',
    description:
      'Instrument Surfacekraft pipelines with OpenTelemetry ActivitySource traces, Meter histograms/counters, structured logging, and typed A2uiError exceptions.',
  },
  'playground-and-providers.md': {
    id: 'docs/playground-and-providers',
    order: 12,
    station: '12',
    description:
      'Launch the 4-rail interactive Playground (A2UI, Intelligent UI, MCP Apps, Auto) and configure OpenAI, Azure AI Foundry, OpenRouter, or local providers via env vars, appsettings.json, or the runtime UI drawer.',
  },
  'intelligent-ui.md': {
    id: 'docs/intelligent-ui',
    order: 8,
    station: '08',
    description:
      'Stream sandboxed Intelligent UI HTML/CSS/SVG/JS widgets via UseIntelligentUi() or ASP.NET Core with IUI001–IUI007 validation, typed host functions, multi-provider delta plugins, and 4-rail routing with IntelligentUiAguiAgent.',
  },
  'mcp-apps.md': {
    id: 'docs/mcp-apps',
    order: 9,
    station: '09',
    description:
      'Author and host SEP-1865 MCP Apps with UseMcpApps(), McpClientAppHostBackend, AddMcpAppClient, McpAppClientSession, live tool-input-partial streaming, cross-rail model context, confirmation tokens, and collision policies.',
  },
};

const ALERT_MAP: Record<string, string> = {
  NOTE: ':::note',
  TIP: ':::tip',
  IMPORTANT: ':::note[Important]',
  WARNING: ':::caution',
  CAUTION: ':::danger',
};

function convertGithubAlerts(markdown: string): string {
  const lines = markdown.replace(/\r\n/g, '\n').split('\n');
  const out: string[] = [];
  let i = 0;

  while (i < lines.length) {
    const headerMatch = lines[i].match(/^>\s*\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]\s*$/i);
    if (headerMatch) {
      const directive = ALERT_MAP[headerMatch[1].toUpperCase()] ?? ':::note';
      out.push(directive);
      i += 1;
      while (i < lines.length && /^>\s?/.test(lines[i])) {
        out.push(lines[i].replace(/^>\s?/, ''));
        i += 1;
      }
      out.push(':::');
      continue;
    }
    out.push(lines[i]);
    i += 1;
  }

  return out.join('\n');
}

const GUIDE_ID_BY_FILENAME = new Map(
  Object.entries(GUIDE_META).map(([fileName, meta]) => [fileName.toLowerCase(), meta.id])
);

function getGitHubPathKind(absPath: string, rawPath: string): 'blob' | 'tree' {
  if (rawPath.endsWith('/')) {
    return 'tree';
  }
  try {
    return statSync(absPath).isDirectory() ? 'tree' : 'blob';
  } catch {
    return 'blob';
  }
}

function rewriteRelativeLinks(
  markdown: string,
  baseUrl: string,
  sourceAbsPath: string,
  repoRoot: string
): string {
  const prefix = baseUrl === '/' ? '' : baseUrl.replace(/\/$/, '');
  const sourceDir = path.dirname(sourceAbsPath);
  const lines = markdown.split('\n');
  let activeFence: string | null = null;

  return lines
    .map((line) => {
      const fenceMatch = line.match(/^\s*(`{3,}|~{3,})/);
      if (fenceMatch) {
        const marker = fenceMatch[1];
        if (!activeFence) {
          activeFence = marker;
        } else if (
          marker[0] === activeFence[0] &&
          marker.length >= activeFence.length &&
          /^\s*(`{3,}|~{3,})\s*$/.test(line)
        ) {
          activeFence = null;
        }
        return line;
      }
      if (activeFence) {
        return line;
      }

      return line.replace(
        /\]\(([^)\s]+)((?:\s+"[^"]*")?)\)/g,
        (match, rawTarget: string, title = '') => {
          if (/^(?:[a-z][a-z0-9+.-]*:|\/\/|\/|#)/i.test(rawTarget)) {
            return match;
          }

          const suffixIndex = rawTarget.search(/[?#]/);
          const rawPath = suffixIndex >= 0 ? rawTarget.slice(0, suffixIndex) : rawTarget;
          const suffix = suffixIndex >= 0 ? rawTarget.slice(suffixIndex) : '';
          if (!rawPath) {
            return match;
          }

          const resolvedAbsPath = path.resolve(sourceDir, rawPath);
          const repoRelPath = path.relative(repoRoot, resolvedAbsPath).replace(/\\/g, '/');
          if (!repoRelPath || repoRelPath.startsWith('..') || path.isAbsolute(repoRelPath)) {
            return match;
          }

          if (repoRelPath.startsWith('docs/')) {
            const docFileName = repoRelPath.slice('docs/'.length).toLowerCase();
            const guideId = GUIDE_ID_BY_FILENAME.get(docFileName);
            if (guideId) {
              return `](${prefix}/${guideId}/${suffix}${title})`;
            }
          }

          const kind = getGitHubPathKind(resolvedAbsPath, rawPath);
          return `](${REPO_URL}/${kind}/${REPO_BRANCH}/${repoRelPath}${suffix}${title})`;
        }
      );
    })
    .join('\n');
}

function extractTitleAndBody(raw: string, fallbackTitle: string): { title: string; body: string } {
  const normalized = raw.replace(/\r\n/g, '\n');
  const lines = normalized.split('\n');
  if (lines[0]?.startsWith('# ')) {
    const rawHeading = lines[0].slice(2).trim();
    const cleanTitle = rawHeading.replace(/`/g, '');
    const rest = lines.slice(1).join('\n').replace(/^\n+/, '');
    return { title: cleanTitle || fallbackTitle, body: rest };
  }
  return { title: fallbackTitle, body: normalized };
}

const repoDocsLoader = {
  name: 'surfacekraft-repo-docs-loader',
  load: async (context: any) => {
    const docsDirUrl = new URL('../docs/', context.config.root);
    const docsDir = fileURLToPath(docsDirUrl);
    const repoRoot = path.resolve(docsDir, '..');
    const baseUrl = context.config.base || '/';

    const mdEntryType = context.entryTypes.get('.md');
    const renderEntry = await mdEntryType.getRenderFunction(context.config);

    context.store.clear();

    for (const [fileName, meta] of Object.entries(GUIDE_META)) {
      const absPath = path.join(docsDir, fileName);
      const raw = await fs.readFile(absPath, 'utf-8');
      const { title, body: strippedBody } = extractTitleAndBody(raw, fileName.replace(/\.md$/, ''));
      const transformed = rewriteRelativeLinks(
        convertGithubAlerts(strippedBody),
        baseUrl,
        absPath,
        repoRoot
      );

      const relativePath = path.relative(fileURLToPath(context.config.root), absPath).replace(/\\/g, '/');
      const digest = context.generateDigest(raw);

      const data = await context.parseData({
        id: meta.id,
        data: {
          title,
          description: meta.description,
          editUrl: `${REPO_URL}/edit/${REPO_BRANCH}/docs/${fileName}`,
          sidebar: {
            order: meta.order,
          },
        },
        filePath: relativePath,
      });

      const rendered = await renderEntry({
        id: meta.id,
        data,
        body: transformed,
        filePath: relativePath,
        digest,
      });

      context.store.set({
        id: meta.id,
        data,
        body: transformed,
        filePath: relativePath,
        digest,
        rendered,
      });
    }
  },
};

export const collections = {
  docs: defineCollection({
    loader: repoDocsLoader,
    schema: docsSchema(),
  }),
};
