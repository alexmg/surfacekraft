import fs from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const siteRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const distDir = path.join(siteRoot, 'dist');

async function walkHtml(dir) {
  const entries = await fs.readdir(dir, { withFileTypes: true });
  const files = [];
  for (const entry of entries) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      files.push(...(await walkHtml(full)));
    } else if (entry.name.endsWith('.html')) {
      files.push(full);
    }
  }
  return files;
}

function decodeHtmlAttr(val) {
  return val
    .replace(/&amp;/g, '&')
    .replace(/&quot;/g, '"')
    .replace(/&#39;/g, "'")
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>');
}

function routeFromHtml(filePath) {
  const rel = path.relative(distDir, filePath).replace(/\\/g, '/');
  if (rel === 'index.html') return '/';
  if (rel.endsWith('/index.html')) return `/${rel.slice(0, -'index.html'.length)}`;
  return `/${rel}`;
}

async function main() {
  const htmlFiles = await walkHtml(distDir);
  const routes = new Map();

  for (const file of htmlFiles) {
    const html = await fs.readFile(file, 'utf8');
    const route = routeFromHtml(file);
    const ids = new Set();
    for (const m of html.matchAll(/\bid="([^"]+)"/g)) {
      ids.add(decodeHtmlAttr(m[1]));
    }
    routes.set(route, { file, html, ids });
  }

  const broken = [];
  for (const [route, { html }] of routes) {
    for (const m of html.matchAll(/\bhref="([^"]+)"/g)) {
      const href = decodeHtmlAttr(m[1]);
      if (/^(?:https?:|mailto:|tel:|data:|javascript:|\/\/)/i.test(href)) continue;

      const hashIdx = href.indexOf('#');
      const queryIdx = href.indexOf('?');
      const pathEnd =
        hashIdx >= 0 && queryIdx >= 0
          ? Math.min(hashIdx, queryIdx)
          : hashIdx >= 0
            ? hashIdx
            : queryIdx >= 0
              ? queryIdx
              : href.length;

      const rawPath = href.slice(0, pathEnd);
      const fragment = hashIdx >= 0 ? href.slice(hashIdx + 1) : '';

      let targetRoute = route;
      if (rawPath) {
        targetRoute = rawPath.startsWith('/')
          ? rawPath
          : path.posix.resolve(path.posix.dirname(route.endsWith('/') ? `${route}index` : route), rawPath);
        if (!targetRoute.endsWith('.html') && !targetRoute.endsWith('/') && !path.posix.extname(targetRoute)) {
          targetRoute += '/';
        }
      }

      const fileCandidate = path.join(distDir, targetRoute.replace(/^\//, ''));
      const targetEntry = routes.get(targetRoute);
      if (!targetEntry) {
        try {
          await fs.access(fileCandidate);
        } catch {
          broken.push(`${route} -> ${href} (missing route)`);
        }
        continue;
      }

      if (fragment && !targetEntry.ids.has(fragment)) {
        broken.push(`${route} -> ${href} (missing #${fragment})`);
      }
    }
  }

  if (broken.length > 0) {
    console.error(`Broken internal links/anchors (${broken.length}):`);
    for (const item of broken) console.error(`  - ${item}`);
    process.exit(1);
  }

  console.log(`Checked ${routes.size} HTML pages: 0 broken internal links or anchors.`);
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
