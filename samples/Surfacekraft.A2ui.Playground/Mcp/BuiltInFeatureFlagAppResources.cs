using System.ComponentModel;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Surfacekraft.McpApps;

namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Example <c>text/html;profile=mcp-app</c> resource serving the interactive
/// Feature Flag &amp; Rollout Console and its per-flag JSON audit resources.
/// </summary>
[McpServerResourceType]
public sealed class BuiltInFeatureFlagAppResources
{
    public const string ConsoleUri = "ui://demo/feature-flags.html";
    public const string AuditUriTemplate = "ui://demo/flags/{flagKey}/audit.json";

    [McpServerResource(
        UriTemplate = ConsoleUri,
        Name = "feature-flags",
        Title = "Feature Flag Console",
        MimeType = McpAppConstants.HtmlMimeType)]
    [Description("Interactive MCP App feature flag and rollout console speaking SEP-1865 JSON-RPC over postMessage.")]
    public static TextResourceContents GetConsole()
    {
        var meta = McpAppResourceBuilder.CreateResourceMeta(
            csp: new McpUiResourceCsp(),
            permissions: [],
            prefersBorder: true);

        return McpAppResourceBuilder.CreateHtmlResource(ConsoleUri, ConsoleHtml, meta);
    }

    [McpServerResource(
        UriTemplate = AuditUriTemplate,
        Name = "feature-flag-audit",
        Title = "Feature Flag Audit Log",
        MimeType = "application/json")]
    [Description("Returns the audit trail for a single feature flag as JSON (demonstrates guest resources/read).")]
    public static TextResourceContents GetAuditLog(string flagKey) => new()
    {
        Uri = $"ui://demo/flags/{flagKey}/audit.json",
        MimeType = "application/json",
        Text = BuiltInFeatureFlagAppTools.GetAuditJson(flagKey),
    };

    private const string ConsoleHtml = """
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1" />
          <title>Feature Flag Console</title>
          <style>
            *, *::before, *::after { box-sizing: border-box; }
            :root {
              --bg-1: var(--color-background-primary, #ffffff);
              --bg-2: var(--color-background-secondary, #f7f6f3);
              --bg-3: var(--color-background-tertiary, #efeee9);
              --bg-ok: var(--color-background-success, #eaf3de);
              --bg-warn: var(--color-background-warning, #faeeda);
              --bg-danger: var(--color-background-danger, #fcebeb);
              --fg-1: var(--color-text-primary, #1a1a1a);
              --fg-2: var(--color-text-secondary, #63625c);
              --fg-3: var(--color-text-tertiary, #8a8981);
              --fg-ok: var(--color-text-success, #3b6d11);
              --fg-warn: var(--color-text-warning, #854f0b);
              --fg-danger: var(--color-text-danger, #a32d2d);
              --line: var(--color-border-tertiary, rgba(0, 0, 0, 0.12));
              --line-strong: var(--color-border-secondary, rgba(0, 0, 0, 0.22));
              --accent: var(--color-accent, #2563eb);
              --on-accent: var(--color-on-accent, #ffffff);
              --r-md: var(--border-radius-md, 8px);
              --r-lg: var(--border-radius-lg, 12px);
              --sans: var(--font-sans, system-ui, -apple-system, sans-serif);
              --mono: var(--font-mono, ui-monospace, "SF Mono", Consolas, monospace);
            }
            body {
              margin: 0;
              padding: 14px;
              font-family: var(--sans);
              color: var(--fg-1);
              background: var(--bg-1);
              font-size: 13px;
              line-height: 1.4;
            }
            .shell { display: grid; gap: 12px; }
            .header {
              display: flex;
              flex-wrap: wrap;
              align-items: center;
              justify-content: space-between;
              gap: 10px;
              padding-bottom: 10px;
              border-bottom: 1px solid var(--line);
            }
            .title-group { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
            h1 { margin: 0; font-size: 15px; font-weight: 650; letter-spacing: -0.01em; }
            .summary { font-size: 12px; color: var(--fg-2); font-variant-numeric: tabular-nums; }
            .env-tabs {
              display: inline-flex;
              padding: 2px;
              border-radius: var(--r-md);
              border: 1px solid var(--line);
              background: var(--bg-2);
              gap: 2px;
            }
            .env-tab {
              border: 0;
              background: transparent;
              color: var(--fg-2);
              font: 500 12px var(--mono);
              padding: 4px 10px;
              border-radius: calc(var(--r-md) - 2px);
              cursor: pointer;
            }
            .env-tab[aria-pressed="true"] {
              background: var(--bg-1);
              color: var(--fg-1);
              box-shadow: 0 1px 2px rgba(0, 0, 0, 0.08);
            }
            .env-tab.prod[aria-pressed="true"] { color: var(--fg-warn); }
            .toolbar {
              display: flex;
              flex-wrap: wrap;
              align-items: center;
              justify-content: space-between;
              gap: 8px;
            }
            .filters { display: flex; flex-wrap: wrap; gap: 5px; }
            .chip {
              border: 1px solid var(--line);
              background: var(--bg-2);
              color: var(--fg-2);
              border-radius: 999px;
              padding: 3px 10px;
              font-size: 12px;
              cursor: pointer;
            }
            .chip[aria-pressed="true"] {
              border-color: var(--accent);
              background: var(--bg-1);
              color: var(--accent);
              font-weight: 600;
            }
            .search {
              border: 1px solid var(--line);
              background: var(--bg-2);
              color: var(--fg-1);
              border-radius: var(--r-md);
              padding: 5px 10px;
              font-size: 12px;
              min-width: 170px;
            }
            .search:focus { outline: 2px solid var(--accent); outline-offset: 1px; }
            .list { display: grid; gap: 8px; }
            .row {
              border: 1px solid var(--line);
              border-radius: var(--r-lg);
              padding: 11px 12px;
              background: var(--bg-2);
              display: grid;
              gap: 9px;
            }
            .row.killed { border-color: color-mix(in srgb, var(--fg-danger) 40%, var(--line)); }
            .row-top {
              display: flex;
              align-items: flex-start;
              justify-content: space-between;
              gap: 10px;
              flex-wrap: wrap;
            }
            .row-meta { min-width: 0; flex: 1; display: grid; gap: 3px; }
            .row-title { display: flex; align-items: center; gap: 7px; flex-wrap: wrap; }
            .flag-name { font-weight: 600; font-size: 13.5px; }
            .flag-key { font-family: var(--mono); font-size: 11.5px; color: var(--fg-2); }
            .badge {
              font: 600 10.5px var(--mono);
              text-transform: uppercase;
              letter-spacing: 0.03em;
              padding: 2px 6px;
              border-radius: 999px;
              border: 1px solid transparent;
            }
            .badge.live { background: var(--bg-ok); color: var(--fg-ok); }
            .badge.ramp { background: var(--bg-warn); color: var(--fg-warn); }
            .badge.off { background: var(--bg-3); color: var(--fg-2); }
            .badge.killed { background: var(--bg-danger); color: var(--fg-danger); }
            .desc { font-size: 12px; color: var(--fg-2); }
            .rules { display: flex; gap: 5px; flex-wrap: wrap; margin-top: 2px; }
            .rule {
              font: 500 11px var(--mono);
              padding: 1px 6px;
              border-radius: 4px;
              background: var(--bg-1);
              border: 1px solid var(--line);
              color: var(--fg-2);
            }
            .pct-box { text-align: right; font-variant-numeric: tabular-nums; flex: none; }
            .pct { font: 700 18px var(--mono); line-height: 1.1; }
            .owner { font-size: 11px; color: var(--fg-3); }
            .bar-track {
              height: 6px;
              border-radius: 999px;
              background: var(--bg-3);
              overflow: hidden;
            }
            .bar-fill { height: 100%; border-radius: 999px; background: var(--accent); transition: width 160ms ease; }
            .bar-fill.off { background: var(--fg-3); }
            .bar-fill.killed { background: var(--fg-danger); }
            .controls {
              display: flex;
              flex-wrap: wrap;
              align-items: center;
              gap: 8px;
            }
            .slider-wrap { display: flex; align-items: center; gap: 8px; flex: 1; min-width: 170px; }
            input[type="range"] { flex: 1; accent-color: var(--accent); cursor: pointer; }
            .draft-val { font: 600 12px var(--mono); min-width: 36px; text-align: right; font-variant-numeric: tabular-nums; }
            .btn {
              font: 500 12px var(--sans);
              padding: 4px 10px;
              border-radius: var(--r-md);
              border: 1px solid var(--line-strong);
              background: var(--bg-1);
              color: var(--fg-1);
              cursor: pointer;
            }
            .btn:hover:not(:disabled) { background: var(--bg-3); }
            .btn:disabled { opacity: 0.45; cursor: not-allowed; }
            .btn.primary { background: var(--accent); border-color: var(--accent); color: var(--on-accent); font-weight: 600; }
            .btn.primary:hover:not(:disabled) { opacity: 0.92; background: var(--accent); }
            .btn.danger { color: var(--fg-danger); border-color: color-mix(in srgb, var(--fg-danger) 45%, var(--line)); }
            .btn.danger:hover:not(:disabled) { background: var(--bg-danger); }
            .audit {
              border-top: 1px dashed var(--line);
              padding-top: 8px;
              display: grid;
              gap: 5px;
              font-size: 11.5px;
            }
            .audit-item { display: flex; flex-wrap: wrap; gap: 6px; align-items: baseline; color: var(--fg-2); }
            .audit-action { font: 600 11px var(--mono); color: var(--fg-1); }
            .audit-env { font: 500 10.5px var(--mono); padding: 0 5px; border-radius: 4px; background: var(--bg-3); }
            .empty {
              padding: 20px;
              text-align: center;
              color: var(--fg-2);
              border: 1px dashed var(--line);
              border-radius: var(--r-lg);
            }
            .footer {
              display: flex;
              flex-wrap: wrap;
              align-items: center;
              justify-content: space-between;
              gap: 8px;
              padding-top: 8px;
              border-top: 1px solid var(--line);
            }
            .status { font-size: 11.5px; color: var(--fg-2); min-height: 16px; flex: 1; }
            .footer-actions { display: flex; gap: 6px; flex-wrap: wrap; }
            @media (prefers-reduced-motion: reduce) {
              .bar-fill { transition: none; }
            }
          </style>
        </head>
        <body>
          <div class="shell" id="app">
            <div class="header">
              <div class="title-group">
                <h1>Feature Flags</h1>
                <span class="summary" id="summary">Loading…</span>
              </div>
              <div class="env-tabs" id="envTabs" role="group" aria-label="Environment">
                <button type="button" class="env-tab" data-env="dev" aria-pressed="false">dev</button>
                <button type="button" class="env-tab" data-env="staging" aria-pressed="false">staging</button>
                <button type="button" class="env-tab prod" data-env="prod" aria-pressed="true">prod</button>
              </div>
            </div>

            <div class="toolbar">
              <div class="filters" id="filters" role="group" aria-label="Filter by status">
                <button type="button" class="chip" data-status="all" aria-pressed="true">All</button>
                <button type="button" class="chip" data-status="active" aria-pressed="false">Active</button>
                <button type="button" class="chip" data-status="off" aria-pressed="false">Off</button>
                <button type="button" class="chip" data-status="killed" aria-pressed="false">Killed</button>
              </div>
              <input type="search" class="search" id="search" placeholder="Filter flags or owners…" aria-label="Filter flags" />
            </div>

            <div class="list" id="flagList"></div>

            <div class="footer">
              <div class="status" id="status"></div>
              <div class="footer-actions">
                <button type="button" class="btn" id="refreshBtn">Refresh</button>
                <button type="button" class="btn" id="askBtn">Review posture</button>
              </div>
            </div>
          </div>

          <script>
            let nextId = 1;
            const pending = new Map();
            let supportsModelContext = false;
            const state = {
              environment: "prod",
              status: "all",
              query: "",
              flags: [],
              summary: null,
              drafts: new Map(),
              expandedAudit: new Map(),
            };

            function rpcRequest(method, params) {
              const id = nextId++;
              return new Promise((resolve, reject) => {
                pending.set(id, { resolve, reject });
                window.parent.postMessage({ jsonrpc: "2.0", id, method, params }, "*");
              });
            }

            function rpcNotify(method, params) {
              window.parent.postMessage({ jsonrpc: "2.0", method, params }, "*");
            }

            function reportSize() {
              const h = Math.ceil(document.documentElement.scrollHeight);
              rpcNotify("ui/notifications/size-changed", { height: h });
            }

            function setStatus(text) {
              document.getElementById("status").textContent = text;
              reportSize();
            }

            function el(tag, className, text) {
              const node = document.createElement(tag);
              if (className) node.className = className;
              if (text !== undefined) node.textContent = text;
              return node;
            }

            function parseToolResult(result) {
              if (!result) return null;
              if (result.structuredContent) return result.structuredContent;
              const textBlock = Array.isArray(result.content)
                ? result.content.find((b) => b && b.type === "text" && typeof b.text === "string")
                : null;
              if (textBlock) {
                try { return JSON.parse(textBlock.text); } catch { return null; }
              }
              return typeof result === "object" ? result : null;
            }

            function parseResourceText(result) {
              const first = Array.isArray(result?.contents) ? result.contents[0] : null;
              if (!first || typeof first.text !== "string") return null;
              try { return JSON.parse(first.text); } catch { return null; }
            }

            function formatRelative(iso) {
              if (!iso) return "";
              const diffMin = Math.max(0, Math.round((Date.now() - Date.parse(iso)) / 60000));
              if (diffMin < 1) return "just now";
              if (diffMin < 60) return `${diffMin}m ago`;
              const diffHr = Math.round(diffMin / 60);
              if (diffHr < 24) return `${diffHr}h ago`;
              return `${Math.round(diffHr / 24)}d ago`;
            }

            function syncModelContext() {
              if (!supportsModelContext) return;
              const active = state.flags
                .filter((f) => f.state === "live" || f.state === "ramp")
                .map((f) => `${f.key}=${f.rolloutPercent}%`);
              const text = `Viewing feature flags in ${state.environment} (filter=${state.status}). Active: ${active.join(", ") || "none"}.`;
              rpcRequest("ui/update-model-context", {
                content: [{ type: "text", text }],
              }).catch(() => {});
            }

            function updateHeaderControls() {
              document.querySelectorAll("#envTabs .env-tab").forEach((btn) => {
                btn.setAttribute("aria-pressed", String(btn.dataset.env === state.environment));
              });
              document.querySelectorAll("#filters .chip").forEach((btn) => {
                btn.setAttribute("aria-pressed", String(btn.dataset.status === state.status));
              });
              const s = state.summary;
              document.getElementById("summary").textContent = s
                ? `${s.total} flags · ${s.active} active · ${s.ramping} ramping${s.killed > 0 ? ` · ${s.killed} killed` : ""}`
                : "";
            }

            function renderFlags() {
              updateHeaderControls();
              const list = document.getElementById("flagList");
              list.replaceChildren();

              if (!state.flags.length) {
                list.appendChild(el("div", "empty", "No feature flags match this filter."));
                reportSize();
                return;
              }

              for (const flag of state.flags) {
                const draftPct = state.drafts.has(flag.key) ? state.drafts.get(flag.key) : flag.rolloutPercent;
                const row = el("div", `row ${flag.state}`);

                const top = el("div", "row-top");
                const meta = el("div", "row-meta");
                const titleLine = el("div", "row-title");
                titleLine.appendChild(el("span", "flag-name", flag.name));
                titleLine.appendChild(el("code", "flag-key", flag.key));
                titleLine.appendChild(el("span", `badge ${flag.state}`, flag.state));
                meta.appendChild(titleLine);
                meta.appendChild(el("div", "desc", flag.description));

                if (Array.isArray(flag.rules) && flag.rules.length > 0) {
                  const rules = el("div", "rules");
                  for (const rule of flag.rules) {
                    rules.appendChild(el("span", "rule", rule));
                  }
                  meta.appendChild(rules);
                }

                const pctBox = el("div", "pct-box");
                pctBox.appendChild(el("div", "pct", `${flag.rolloutPercent}%`));
                pctBox.appendChild(el("div", "owner", `${flag.owner} · ${formatRelative(flag.updatedAt)}`));

                top.appendChild(meta);
                top.appendChild(pctBox);
                row.appendChild(top);

                const track = el("div", "bar-track");
                const fill = el("div", `bar-fill ${flag.state === "killed" ? "killed" : flag.state === "off" ? "off" : ""}`);
                fill.style.width = `${draftPct}%`;
                track.appendChild(fill);
                row.appendChild(track);

                const controls = el("div", "controls");
                const sliderWrap = el("div", "slider-wrap");
                const slider = document.createElement("input");
                slider.type = "range";
                slider.min = "0";
                slider.max = "100";
                slider.step = "5";
                slider.value = String(draftPct);
                slider.setAttribute("aria-label", `Rollout percent for ${flag.key}`);

                const draftVal = el("span", "draft-val", `${draftPct}%`);
                const applyBtn = el("button", "btn primary", "Apply");
                applyBtn.type = "button";
                applyBtn.disabled = draftPct === flag.rolloutPercent && !flag.killed;

                slider.addEventListener("input", () => {
                  const next = Number(slider.value);
                  state.drafts.set(flag.key, next);
                  draftVal.textContent = `${next}%`;
                  fill.style.width = `${next}%`;
                  applyBtn.disabled = next === flag.rolloutPercent && !flag.killed;
                });

                applyBtn.addEventListener("click", () => applyRollout(flag.key, Number(slider.value)));

                sliderWrap.appendChild(slider);
                sliderWrap.appendChild(draftVal);
                controls.appendChild(sliderWrap);
                controls.appendChild(applyBtn);

                const auditBtn = el(
                  "button",
                  "btn",
                  state.expandedAudit.has(flag.key) ? "Hide audit" : `Audit (${flag.auditCount ?? 0})`,
                );
                auditBtn.type = "button";
                auditBtn.addEventListener("click", () => toggleAudit(flag.key));
                controls.appendChild(auditBtn);

                const killBtn = el("button", "btn danger", "Kill");
                killBtn.type = "button";
                killBtn.disabled = flag.killed;
                killBtn.addEventListener("click", () => killFlag(flag.key));
                controls.appendChild(killBtn);

                row.appendChild(controls);

                if (state.expandedAudit.has(flag.key)) {
                  const entries = state.expandedAudit.get(flag.key) || [];
                  const auditDiv = el("div", "audit");
                  if (!entries.length) {
                    auditDiv.appendChild(el("div", "audit-item", "No audit events recorded."));
                  } else {
                    for (const entry of entries) {
                      const item = el("div", "audit-item");
                      item.appendChild(el("span", "audit-env", entry.environment));
                      item.appendChild(el("span", "audit-action", entry.action));
                      item.appendChild(el("span", "", `${entry.detail} · ${entry.actor} (${formatRelative(entry.timestamp)})`));
                      auditDiv.appendChild(item);
                    }
                  }
                  row.appendChild(auditDiv);
                }

                list.appendChild(row);
              }

              reportSize();
            }

            function applyPayload(data) {
              if (!data || typeof data !== "object") return;
              if (data.environment) state.environment = data.environment;
              if (data.summary) state.summary = data.summary;
              if (Array.isArray(data.flags)) {
                state.flags = data.flags;
                state.drafts.clear();
              }
              renderFlags();
              syncModelContext();
            }

            async function refreshFlags(note) {
              setStatus(`Loading ${state.environment} flags…`);
              try {
                const res = await rpcRequest("tools/call", {
                  name: "list_flags",
                  arguments: {
                    environment: state.environment,
                    query: state.query || undefined,
                    status: state.status === "all" ? undefined : state.status,
                  },
                });
                const parsed = parseToolResult(res);
                if (parsed) applyPayload(parsed);
                setStatus(note || `Synced ${state.environment} via read-only tools/call.`);
              } catch (err) {
                setStatus(err.message);
              }
            }

            async function applyRollout(flagKey, rolloutPercent) {
              setStatus(`Requesting confirmation to set ${flagKey} to ${rolloutPercent}% in ${state.environment}…`);
              try {
                const res = await rpcRequest("tools/call", {
                  name: "update_flag_rollout",
                  arguments: {
                    flagKey,
                    environment: state.environment,
                    rolloutPercent,
                    enabled: rolloutPercent > 0,
                  },
                });
                const parsed = parseToolResult(res);
                if (parsed?.ok === false) {
                  setStatus(parsed.error || "Update failed.");
                  return;
                }
                if (state.expandedAudit.has(flagKey)) {
                  await loadAudit(flagKey);
                }
                await refreshFlags(parsed?.message || `Updated ${flagKey} in ${state.environment}.`);
              } catch (err) {
                setStatus(err.message);
                renderFlags();
              }
            }

            async function killFlag(flagKey) {
              setStatus(`Requesting destructive confirmation to kill ${flagKey} in ${state.environment}…`);
              try {
                const res = await rpcRequest("tools/call", {
                  name: "kill_flag",
                  arguments: {
                    flagKey,
                    environment: state.environment,
                    reason: "Manual kill switch from Feature Flag Console",
                  },
                });
                const parsed = parseToolResult(res);
                if (parsed?.ok === false) {
                  setStatus(parsed.error || "Kill failed.");
                  return;
                }
                if (state.expandedAudit.has(flagKey)) {
                  await loadAudit(flagKey);
                }
                await refreshFlags(parsed?.message || `Killed ${flagKey} in ${state.environment}.`);
              } catch (err) {
                setStatus(err.message);
              }
            }

            async function loadAudit(flagKey) {
              const uri = `ui://demo/flags/${encodeURIComponent(flagKey)}/audit.json`;
              const res = await rpcRequest("resources/read", { uri });
              const parsed = parseResourceText(res);
              if (parsed && Array.isArray(parsed.entries)) {
                state.expandedAudit.set(flagKey, parsed.entries);
              }
            }

            async function toggleAudit(flagKey) {
              if (state.expandedAudit.has(flagKey)) {
                state.expandedAudit.delete(flagKey);
                renderFlags();
                return;
              }
              setStatus(`Reading audit log for ${flagKey} via resources/read…`);
              try {
                await loadAudit(flagKey);
                renderFlags();
                setStatus(`Loaded audit log for ${flagKey} via resources/read.`);
              } catch (err) {
                setStatus(err.message);
              }
            }

            window.addEventListener("message", (event) => {
              const msg = event.data;
              if (!msg || msg.jsonrpc !== "2.0") return;
              if (msg.id !== undefined && pending.has(msg.id)) {
                const { resolve, reject } = pending.get(msg.id);
                pending.delete(msg.id);
                if (msg.error) reject(new Error(msg.error.message || "RPC error"));
                else resolve(msg.result);
                return;
              }
              if (msg.method === "ui/notifications/tool-input" && msg.params) {
                if (msg.params.environment) state.environment = msg.params.environment;
                if (msg.params.status) state.status = msg.params.status;
                if (typeof msg.params.query === "string") {
                  state.query = msg.params.query;
                  document.getElementById("search").value = msg.params.query;
                }
                updateHeaderControls();
              } else if (msg.method === "ui/notifications/tool-result") {
                const parsed = parseToolResult(msg.params);
                if (parsed) applyPayload(parsed);
              }
            });

            document.querySelectorAll("#envTabs .env-tab").forEach((btn) => {
              btn.addEventListener("click", () => {
                state.environment = btn.dataset.env;
                state.drafts.clear();
                refreshFlags();
              });
            });

            document.querySelectorAll("#filters .chip").forEach((btn) => {
              btn.addEventListener("click", () => {
                state.status = btn.dataset.status;
                refreshFlags();
              });
            });

            let searchTimer = null;
            document.getElementById("search").addEventListener("input", (e) => {
              state.query = e.target.value;
              clearTimeout(searchTimer);
              searchTimer = setTimeout(() => refreshFlags(), 180);
            });

            document.getElementById("refreshBtn").addEventListener("click", () => refreshFlags());
            document.getElementById("askBtn").addEventListener("click", () => {
              const summary = state.flags
                .map((f) => `${f.key}: ${f.state} (${f.rolloutPercent}%)`)
                .join(", ");
              rpcRequest("ui/message", {
                role: "user",
                content: [{
                  type: "text",
                  text: `Review the rollout posture and risks for ${state.environment} feature flags: ${summary}.`,
                }],
              }).catch(() => {});
            });

            if (typeof ResizeObserver !== "undefined") {
              new ResizeObserver(() => reportSize()).observe(document.getElementById("app"));
            }

            (async () => {
              const init = await rpcRequest("ui/initialize", {
                appInfo: { name: "feature-flags", version: "1.0.0" },
                protocolVersion: "2026-01-26",
              }).catch(() => null);
              supportsModelContext = Boolean(init?.hostCapabilities?.updateModelContext);
              rpcNotify("ui/notifications/initialized", {});
              reportSize();
            })();
          </script>
        </body>
        </html>
        """;
}
