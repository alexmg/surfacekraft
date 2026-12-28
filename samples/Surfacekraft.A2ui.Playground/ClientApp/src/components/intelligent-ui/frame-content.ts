import type { IntelligentUiContent } from "./schema";

export const SANDBOX_RESIZE_TYPE = "__sk_iui_resize";
export const SANDBOX_READY_TYPE = "__sk_iui_ready";
export const SANDBOX_RPC_CALL_TYPE = "__sk_iui_rpc_call";
export const SANDBOX_RPC_RESULT_TYPE = "__sk_iui_rpc_result";
export const SANDBOX_RUN_TYPE = "__sk_iui_run";
export const SANDBOX_RUN_RESULT_TYPE = "__sk_iui_run_result";
export const SANDBOX_ERROR_TYPE = "__sk_iui_error";
export const SANDBOX_THEME_TYPE = "__sk_iui_theme";
export const SANDBOX_CSS_TYPE = "__sk_iui_css";
export const SANDBOX_PREVIEW_UPDATE_TYPE = "__sk_iui_preview_update";

/**
 * Strict CSP enforced inside the sandboxed iframe: scripts and fetch/connect
 * are restricted to the four curated CDN origins, preventing exfiltration to
 * arbitrary hosts while permitting Three.js, D3, GSAP, Chart.js, and Leaflet.
 */
export const SANDBOX_CSP_META = `<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'unsafe-inline' 'unsafe-eval' https://cdnjs.cloudflare.com https://esm.sh https://cdn.jsdelivr.net https://unpkg.com; style-src 'unsafe-inline' https://cdnjs.cloudflare.com https://cdn.jsdelivr.net https://unpkg.com; img-src data: blob: https://basemap.nationalmap.gov https://upload.wikimedia.org https://thumb.wikimedia.org; font-src data: https://cdnjs.cloudflare.com https://cdn.jsdelivr.net; connect-src https://cdnjs.cloudflare.com https://esm.sh https://cdn.jsdelivr.net https://unpkg.com;">`;

export const SANDBOX_IMPORTMAP = `<script type="importmap">
{
  "imports": {
    "three": "https://esm.sh/three@0.172.0",
    "three/addons/": "https://esm.sh/three@0.172.0/examples/jsm/",
    "gsap": "https://esm.sh/gsap@3.12.7",
    "d3": "https://esm.sh/d3@7.9.0",
    "chart.js": "https://esm.sh/chart.js@4.4.8",
    "chart.js/auto": "https://esm.sh/chart.js@4.4.8/auto"
  }
}
</script>`;

function buildBootstrapScript(nonce: string, remoteNames: readonly string[], isPreview: boolean): string {
  const safeNonce = JSON.stringify(nonce);
  const safeNames = JSON.stringify(remoteNames);
  return `<script>
(function () {
  var NONCE = ${safeNonce};
  var REMOTE_NAMES = ${safeNames};
  var pendingCalls = Object.create(null);
  var callSeq = 0;

  var remote = {};
  REMOTE_NAMES.forEach(function (name) {
    remote[name] = function (args) {
      return new Promise(function (resolve, reject) {
        var id = "rpc-" + (++callSeq);
        pendingCalls[id] = { resolve: resolve, reject: reject };
        window.parent.postMessage({
          type: ${JSON.stringify(SANDBOX_RPC_CALL_TYPE)},
          nonce: NONCE,
          id: id,
          name: name,
          args: args === undefined ? {} : args
        }, "*");
      });
    };
  });

  window.Websandbox = {
    connection: {
      remote: remote
    }
  };

  function reportHeight() {
    var body = document.body;
    var doc = document.documentElement;
    if (!body || !doc) return;
    var h = Math.max(body.scrollHeight, body.offsetHeight, doc.scrollHeight);
    window.parent.postMessage({
      type: ${JSON.stringify(SANDBOX_RESIZE_TYPE)},
      nonce: NONCE,
      height: h
    }, "*");
  }

  var inSyncRun = false;
  var activeRunError = null;

  function formatError(err, fallback) {
    if (err && typeof err.message === "string" && err.message) {
      return err.message;
    }
    if (typeof err === "string" && err) {
      return err;
    }
    return fallback;
  }

  window.addEventListener("error", function (ev) {
    var msg = formatError(ev.error, ev.message || "Script execution failed");
    if (inSyncRun) {
      if (activeRunError === null) {
        activeRunError = msg;
      }
      ev.preventDefault();
      return;
    }
    window.parent.postMessage({
      type: ${JSON.stringify(SANDBOX_ERROR_TYPE)},
      nonce: NONCE,
      error: msg
    }, "*");
  });

  window.addEventListener("unhandledrejection", function (ev) {
    var msg = formatError(ev.reason, "Unhandled promise rejection");
    window.parent.postMessage({
      type: ${JSON.stringify(SANDBOX_ERROR_TYPE)},
      nonce: NONCE,
      error: msg
    }, "*");
  });

  function runClassicScript(code) {
    inSyncRun = true;
    activeRunError = null;
    var scriptEl = document.createElement("script");
    scriptEl.textContent = code;
    try {
      (document.head || document.documentElement).appendChild(scriptEl);
    } catch (err) {
      if (activeRunError === null) {
        activeRunError = formatError(err, "Script execution failed");
      }
    } finally {
      inSyncRun = false;
      if (scriptEl.parentNode) {
        scriptEl.parentNode.removeChild(scriptEl);
      }
    }
    return activeRunError;
  }

  window.addEventListener("message", function (ev) {
    var data = ev.data;
    if (!data || data.nonce !== NONCE) return;

    if (data.type === ${JSON.stringify(SANDBOX_RPC_RESULT_TYPE)}) {
      var pending = pendingCalls[data.id];
      if (!pending) return;
      delete pendingCalls[data.id];
      if (data.error) pending.reject(new Error(data.error));
      else pending.resolve(data.result);
      return;
    }

    if (data.type === ${JSON.stringify(SANDBOX_THEME_TYPE)}) {
      var styleEl = document.getElementById("__sk-theme");
      if (styleEl && typeof data.css === "string") {
        styleEl.textContent = data.css;
        requestAnimationFrame(reportHeight);
      }
      return;
    }

    if (data.type === ${JSON.stringify(SANDBOX_CSS_TYPE)}) {
      var widgetStyleEl = document.getElementById("__sk-widget-css");
      if (widgetStyleEl && typeof data.css === "string") {
        widgetStyleEl.textContent = data.css;
        requestAnimationFrame(reportHeight);
      }
      return;
    }

    if (${isPreview ? "true" : "false"} && data.type === ${JSON.stringify(SANDBOX_PREVIEW_UPDATE_TYPE)}) {
      var previewStyle = document.getElementById("__sk-preview-css");
      if (previewStyle && typeof data.css === "string") {
        previewStyle.textContent = data.css;
      }
      if (typeof data.bodyHtml === "string" && document.body) {
        document.body.innerHTML = data.bodyHtml;
      }
      requestAnimationFrame(reportHeight);
      return;
    }

    if (data.type === ${JSON.stringify(SANDBOX_RUN_TYPE)}) {
      var runId = data.id;
      // Execute as a genuine classic <script> element so const/let/class and
      // strict-mode function/var declarations bind to the global environment
      // record and persist across jsFunctions -> jsExpressions calls.
      var errMsg = runClassicScript(String(data.code || ""));
      if (errMsg !== null) {
        window.parent.postMessage({ type: ${JSON.stringify(SANDBOX_RUN_RESULT_TYPE)}, nonce: NONCE, id: runId, ok: false, error: errMsg }, "*");
      } else {
        requestAnimationFrame(reportHeight);
        window.parent.postMessage({ type: ${JSON.stringify(SANDBOX_RUN_RESULT_TYPE)}, nonce: NONCE, id: runId, ok: true }, "*");
      }
    }
  });

  function startObserver() {
    if (typeof ResizeObserver !== "undefined" && document.body) {
      var ro = new ResizeObserver(function () { reportHeight(); });
      ro.observe(document.body);
    }
    reportHeight();
    window.parent.postMessage({ type: ${JSON.stringify(SANDBOX_READY_TYPE)}, nonce: NONCE }, "*");
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", startObserver, { once: true });
  } else {
    startObserver();
  }
})();
</script>`;
}

function ensureHead(html: string): string {
  if (/<head[\s>]/i.test(html)) return html;
  return `<head></head>${html}`;
}

function escapeHtmlAttr(value: string): string {
  return value.replaceAll("&", "&amp;").replaceAll('"', "&quot;").replaceAll("<", "&lt;").replaceAll(">", "&gt;");
}

function buildCspMeta(cspOverride?: string): string {
  if (!cspOverride || !cspOverride.trim()) return SANDBOX_CSP_META;
  return `<meta http-equiv="Content-Security-Policy" content="${escapeHtmlAttr(cspOverride.trim())}">`;
}

function buildImportMapTag(importMapOverride?: { imports: Record<string, string> }): string {
  if (!importMapOverride?.imports || Object.keys(importMapOverride.imports).length === 0) {
    return SANDBOX_IMPORTMAP;
  }
  const safeJson = JSON.stringify({ imports: importMapOverride.imports }).replaceAll("<", "\\u003c");
  return `<script type="importmap">${safeJson}</script>`;
}

export function buildPreviewSrcDoc(
  nonce: string,
  themeCss: string,
  css?: string,
  previewStyles?: string,
  initialBodyHtml?: string,
  cspOverride?: string,
): string {
  const head = [
    buildCspMeta(cspOverride),
    `<style id="__sk-theme">${themeCss}</style>`,
    `<style>html, body { overflow: hidden !important; }</style>`,
    `<style id="__sk-preview-css">${css ?? ""}</style>`,
    previewStyles ?? "",
    buildBootstrapScript(nonce, [], true),
  ].join("");

  return `<!doctype html><html><head>${head}</head><body>${initialBodyHtml ?? ""}</body></html>`;
}

export function buildFinalSrcDoc(
  nonce: string,
  themeCss: string,
  html: string,
  css: string | undefined,
  remoteNames: readonly string[],
  cspOverride?: string,
  importMapOverride?: { imports: Record<string, string> },
): string {
  const headContent = [
    buildCspMeta(cspOverride),
    buildImportMapTag(importMapOverride),
    `<style id="__sk-theme">${themeCss}</style>`,
    `<style id="__sk-widget-css">${css ?? ""}</style>`,
    buildBootstrapScript(nonce, remoteNames, false),
  ].join("");

  const withHead = ensureHead(html);
  const openTag = withHead.match(/<head(?:\s[^>]*)?>/i);
  if (!openTag || openTag.index === undefined) {
    return `<!doctype html><html><head>${headContent}</head><body>${html}</body></html>`;
  }

  const insertAt = openTag.index + openTag[0].length;
  const assembled =
    withHead.slice(0, insertAt) + headContent + withHead.slice(insertAt);
  return /<!doctype/i.test(assembled) ? assembled : `<!doctype html>${assembled}`;
}

export function assembleStandaloneHtml(
  content: IntelligentUiContent,
  themeCss: string,
): string {
  const fullHtml = content.html?.join("") ?? "";
  const css = content.css ?? "";
  const scripts: string[] = [];
  if (content.jsFunctions?.trim()) {
    scripts.push(`<script>\n${content.jsFunctions}\n</script>`);
  }
  if (content.jsExpressions?.length) {
    for (const expr of content.jsExpressions) {
      if (expr.trim()) {
        scripts.push(`<script>\n${expr}\n</script>`);
      }
    }
  }

  const headContent = [
    `<meta charset="utf-8" />`,
    `<meta name="viewport" content="width=device-width, initial-scale=1" />`,
    SANDBOX_IMPORTMAP,
    `<style>${themeCss}</style>`,
    css ? `<style>${css}</style>` : "",
  ].join("\n");

  const bodyClose = /<\/body>/i;
  const injectedScripts = scripts.join("\n");
  if (bodyClose.test(fullHtml)) {
    const withHead = ensureHead(fullHtml);
    const openTag = withHead.match(/<head(?:\s[^>]*)?>/i);
    const headMerged =
      openTag && openTag.index !== undefined
        ? withHead.slice(0, openTag.index + openTag[0].length) +
          "\n" +
          headContent +
          withHead.slice(openTag.index + openTag[0].length)
        : `<head>${headContent}</head>${withHead}`;
    return headMerged.replace(bodyClose, `${injectedScripts}\n</body>`);
  }

  return `<!doctype html>
<html>
<head>
${headContent}
</head>
<body>
${fullHtml}
${injectedScripts}
</body>
</html>`;
}
