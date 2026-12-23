export const SANDBOX_MIN_HEIGHT = 50;
export const SANDBOX_MAX_HEIGHT = 4000;

const SUPPORTED_IFRAME_PERMISSIONS = new Set([
  "camera",
  "microphone",
  "geolocation",
  "clipboard-read",
  "clipboard-write",
]);

export function clampReportedHeight(height: unknown): number | null {
  if (typeof height !== "number" || !Number.isFinite(height)) return null;
  return Math.max(SANDBOX_MIN_HEIGHT, Math.min(Math.ceil(height), SANDBOX_MAX_HEIGHT));
}

export function validateSafeHttpsUrl(rawUrl: unknown): string | null {
  if (typeof rawUrl !== "string") return null;
  const trimmed = rawUrl.trim();
  if (!trimmed) return null;
  try {
    const parsed = new URL(trimmed);
    return parsed.protocol === "https:" ? parsed.toString() : null;
  } catch {
    return null;
  }
}

/**
 * Creates a strictly isolated `<iframe sandbox="allow-scripts">` (never `allow-same-origin`)
 * shared across Intelligent UI widgets and MCP Apps surfaces.
 */
export function createIsolatedSandboxIframe(
  allowPermissions?: readonly string[],
): HTMLIFrameElement {
  const iframe = document.createElement("iframe");
  iframe.setAttribute("sandbox", "allow-scripts");
  iframe.setAttribute("referrerpolicy", "no-referrer");

  if (allowPermissions && allowPermissions.length > 0) {
    const safePerms = allowPermissions
      .map((p) => p.trim().toLowerCase())
      .filter((p) => SUPPORTED_IFRAME_PERMISSIONS.has(p));
    if (safePerms.length > 0) {
      iframe.setAttribute("allow", safePerms.join("; "));
    }
  }

  iframe.style.width = "100%";
  iframe.style.height = "100%";
  iframe.style.border = "none";
  iframe.style.display = "block";
  iframe.style.backgroundColor = "transparent";
  return iframe;
}

/**
 * Injects CSP / theme style / bridge bootstrap tags cleanly into the `<head>` of a guest HTML document
 * (or prepends them if no `<head>` element exists).
 */
export function injectIntoHtmlHead(html: string, headSnippet: string): string {
  const headMatch = /<head\b[^>]*>/i.exec(html);
  if (headMatch) {
    const idx = headMatch.index + headMatch[0].length;
    return `${html.slice(0, idx)}\n${headSnippet}\n${html.slice(idx)}`;
  }

  const htmlMatch = /<html\b[^>]*>/i.exec(html);
  if (htmlMatch) {
    const idx = htmlMatch.index + htmlMatch[0].length;
    return `${html.slice(0, idx)}\n<head>${headSnippet}</head>\n${html.slice(idx)}`;
  }

  return `<!doctype html><html><head><meta charset="utf-8" />${headSnippet}</head><body>${html}</body></html>`;
}
