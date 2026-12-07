# Surfacekraft Site (`site/`)

Standalone [Astro](https://astro.build/) + [Starlight](https://starlight.astro.build/) static site serving the **Surfacekraft** public landing page (`/`) and documentation (`/docs/*`).

All nine documentation guides are loaded directly from [`../docs/*.md`](../docs/README.md) at build time—preserving `docs/` as the single Markdown source of truth while adding Pagefind static search, Expressive Code syntax highlighting, framed Mermaid diagrams, and light/dark theme parity.

## Commands

Run from the repository root:

```powershell
pnpm --dir site install
pnpm --dir site dev       # http://localhost:4321
pnpm --dir site build     # Static output in site/dist/
pnpm --dir site preview   # Preview built site on http://localhost:4321
```

## Deployment Configuration

- `PUBLIC_SITE_URL` — Canonical site origin (defaults to `https://surfacekraft.dev`).
- `PUBLIC_BASE_PATH` — Optional subpath prefix (for example `/surfacekraft` on project GitHub Pages; defaults to `/`).
