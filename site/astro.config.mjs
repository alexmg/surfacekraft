import { defineConfig } from 'astro/config';
import starlight from '@astrojs/starlight';
import { remarkSignalMermaid } from './src/lib/mermaid-plugin.mjs';

const rawBase = process.env.PUBLIC_BASE_PATH?.trim();
const normalizedBase =
  rawBase && rawBase !== '/' ? `/${rawBase.replace(/^\/+|\/+$/g, '')}` : undefined;

export default defineConfig({
  site: process.env.PUBLIC_SITE_URL || 'https://a2ui.net',
  ...(normalizedBase ? { base: normalizedBase } : {}),
  markdown: {
    remarkPlugins: [remarkSignalMermaid],
  },
  integrations: [
    starlight({
      title: 'A2UI.NET',
      description:
        'Modular .NET 10 SDK, Microsoft.Extensions.AI middleware, ASP.NET Core AG-UI & CopilotKit hosting, and Roslyn source generator for the A2UI protocol.',
      favicon: '/favicon.svg',
      // Starlight's built-in hook spawns `npx pagefind` inside `.pnpm/@astrojs+starlight...`, which
      // fails path resolution under pnpm v11 on Windows; `pnpm --dir site build` runs `pagefind --site dist`
      // directly while Header.astro keeps Starlight's `<Search />` modal active. Remove once upstream switches from npx.
      pagefind: false,
      social: [
        {
          icon: 'github',
          label: 'GitHub',
          href: 'https://github.com/alexmg/a2ui-dotnet',
        },
      ],
      expressiveCode: {
        themes: ['houston', 'light-plus'],
        styleOverrides: {
          borderRadius: '4px',
          codeFontFamily: "'Chivo Mono Variable', 'Chivo Mono', ui-monospace, SFMono-Regular, Consolas, monospace",
          uiFontFamily: "'Source Sans 3 Variable', 'Source Sans 3', ui-sans-serif, system-ui, sans-serif",
        },
      },
      customCss: [
        '@fontsource/barlow-semi-condensed/500.css',
        '@fontsource/barlow-semi-condensed/600.css',
        '@fontsource/barlow-semi-condensed/700.css',
        '@fontsource-variable/source-sans-3',
        '@fontsource-variable/chivo-mono',
        './src/styles/signal-atlas.css',
      ],
      components: {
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
          ],
        },
      ],
    }),
  ],
});
