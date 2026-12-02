# A2UI.NET Site (`site/`)

Standalone [Astro](https://astro.build/) + [Starlight](https://starlight.astro.build/) static site serving the **A2UI.NET** public landing page (`/`) and documentation (`/docs/*`).

All nine documentation guides are loaded directly from [`../docs/*.md`](../docs/README.md) at build time—preserving `docs/` as the single Markdown source of truth while adding Pagefind static search, Expressive Code syntax highlighting, Signal Atlas schematic Mermaid diagrams, and light/dark theme parity.

## Commands

Run from the repository root (`D:\alexmg\a2ui-dotnet`):

```powershell
pnpm --dir site install
pnpm --dir site dev       # http://localhost:4321
pnpm --dir site build     # Static output in site/dist/
pnpm --dir site preview   # Preview built site on http://localhost:4321
```

## Deployment Configuration

- `PUBLIC_SITE_URL` — Canonical site origin (defaults to `https://a2ui.net`).
- `PUBLIC_BASE_PATH` — Optional subpath prefix (for example `/a2ui-dotnet` on project GitHub Pages; defaults to `/`).
