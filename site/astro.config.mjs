import { defineConfig } from 'astro/config';
import starlight from '@astrojs/starlight';
import { remarkSignalMermaid } from './src/lib/mermaid-plugin.mjs';

const rawBase = process.env.PUBLIC_BASE_PATH?.trim();
const normalizedBase =
  rawBase && rawBase !== '/' ? `/${rawBase.replace(/^\/+|\/+$/g, '')}` : undefined;

export default defineConfig({
  site: process.env.PUBLIC_SITE_URL || 'https://surfacekraft.dev',
  ...(normalizedBase ? { base: normalizedBase } : {}),
  prefetch: true,
  markdown: {
    remarkPlugins: [remarkSignalMermaid],
  },
  integrations: [
    starlight({
      title: 'Surfacekraft',
      description:
        'Surfacekraft: The idiomatic .NET 10 SDK, Microsoft.Extensions.AI middleware, ASP.NET Core AG-UI & CopilotKit hosting, and Roslyn source generator for the A2UI generative UI protocol.',
      favicon: '/favicon.svg',
      // Starlight's built-in hook spawns `npx pagefind` inside `.pnpm/@astrojs+starlight...`, which
      // fails path resolution under pnpm v11 on Windows; `pnpm --dir site build` runs `pagefind --site dist`
      // directly while Header.astro keeps Starlight's `<Search />` modal active. Remove once upstream switches from npx.
      pagefind: false,
      social: [
        {
          icon: 'github',
          label: 'GitHub',
          href: 'https://github.com/alexmg/surfacekraft',
        },
      ],
      expressiveCode: {
        themes: ['github-dark-default', 'github-light'],
        styleOverrides: {
          borderRadius: '6px',
          codeFontFamily: "'Chivo Mono Variable', 'Chivo Mono', 'Chivo Mono Fallback', ui-monospace, SFMono-Regular, Consolas, monospace",
          uiFontFamily: "'Source Sans 3 Variable', 'Source Sans 3', 'Source Sans 3 Fallback', ui-sans-serif, system-ui, sans-serif",
        },
      },
      customCss: [
        './src/styles/fonts.css',
        './src/styles/signal-workbench.css',
      ],
      components: {
        Head: './src/components/starlight/Head.astro',
        Header: './src/components/starlight/Header.astro',
        Footer: './src/components/starlight/Footer.astro',
      },
      sidebar: [
        {
          label: 'Start & Architecture',
          items: [
            { label: '00 · Overview & Packages', slug: 'docs' },
            { label: '01 · Getting Started', slug: 'docs/getting-started' },
            { label: '02 · Core Concepts & Formats', slug: 'docs/concepts-and-formats' },
          ],
        },
        {
          label: 'SDK & Authoring',
          items: [
            { label: '03 · Catalogs, Validation & Macros', slug: 'docs/catalogs-and-validation' },
            { label: '04 · C# Builders & Source Generator', slug: 'docs/builders-and-source-generator' },
          ],
        },
        {
          label: 'AI, Hosting & Operations',
          items: [
            { label: '05 · Microsoft.Extensions.AI', slug: 'docs/extensions-ai' },
            { label: '06 · Hosting: AG-UI & CopilotKit', slug: 'docs/hosting-agui-and-copilotkit' },
            { label: '07 · Agents, A2A, Skills & RPC', slug: 'docs/agents-a2a-and-rpc' },
            { label: '08 · Observability & Errors', slug: 'docs/observability' },
            { label: '09 · Playground & Providers', slug: 'docs/playground-and-providers' },
            { label: '10 · Open Intelligent UI', slug: 'docs/intelligent-ui' },
          ],
        },
      ],
    }),
  ],
});
