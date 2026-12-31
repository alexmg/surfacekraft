"use client";

import { useMemo, useState } from "react";
import { ArrowDownLeft, ArrowUpRight, Check, Copy, Shield } from "lucide-react";
import { copyText } from "@/lib/copy-text";
import type { McpAppRecord, McpBridgeMessage } from "@/lib/run-store";
import { cn } from "@/lib/utils";
import { focusRing } from "@/components/playground/composer";
import { highlightCode } from "@/components/start/highlight";

function CopyCodeButton({ text, label }: { text: string; label: string }) {
  const [copied, setCopied] = useState(false);
  return (
    <button
      type="button"
      onClick={() => {
        void copyText(text).then((ok) => {
          if (!ok) return;
          setCopied(true);
          window.setTimeout(() => setCopied(false), 1600);
        });
      }}
      className={cn(
        "inline-flex h-7 items-center gap-1.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2 font-mono text-[11.5px] text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground",
        focusRing,
      )}
    >
      {copied ? (
        <Check className="size-3.5 text-[var(--pg-fixed)]" aria-hidden />
      ) : (
        <Copy className="size-3.5" aria-hidden />
      )}
      {copied ? "Copied" : label}
    </button>
  );
}

function formatJson(value: unknown): string {
  if (value === undefined) return "";
  try {
    return JSON.stringify(value, null, 2);
  } catch {
    return String(value);
  }
}

export function McpAppInspectorView({
  app,
  view,
}: {
  app: McpAppRecord;
  view: "html" | "bridge" | "payloads";
}) {
  if (view === "bridge") {
    return <BridgeLogView log={app.bridgeLog} />;
  }
  if (view === "payloads") {
    return <PayloadsView app={app} />;
  }
  return <AppHtmlView app={app} />;
}

function AppHtmlView({ app }: { app: McpAppRecord }) {
  const { content, html } = app;
  const permissions = content.permissions ?? [];
  const highlightedHtml = useMemo(
    () => (html ? highlightCode(html, "html") : ""),
    [html],
  );

  return (
    <div
      data-mcp-inspector="html"
      className="flex min-h-0 flex-1 flex-col bg-[var(--pg-surface)]"
    >
      <div className="flex-none space-y-2.5 border-b border-[var(--pg-line)] bg-[var(--pg-bg)] px-5 py-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="min-w-0">
            <div className="truncate font-mono text-[12px] font-medium text-foreground">
              {content.resourceUri}
            </div>
            <div className="mt-0.5 font-mono text-[11px] text-[var(--pg-dim)]">
              {content.serverName ?? content.serverId} · {content.toolName} ·{" "}
              {content.mimeType ?? "text/html;profile=mcp-app"}
            </div>
          </div>
          {html ? <CopyCodeButton text={html} label="Copy HTML" /> : null}
        </div>
        <div className="rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 py-2">
          <div className="flex flex-wrap items-center gap-1.5 font-mono text-[11px] text-[var(--pg-dim)]">
            <Shield className="size-3.5 text-[var(--wb-blue)]" aria-hidden />
            <span className="font-medium text-foreground">Sandbox:</span>
            <code className="rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-1.5 py-0.5 text-[11px]">
              allow-scripts
            </code>
            <span className="text-[var(--pg-faint)]">·</span>
            <span className="font-medium text-foreground">Permissions:</span>
            {permissions.length ? (
              permissions.map((p) => (
                <code
                  key={p}
                  className="rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-1.5 py-0.5 text-[11px]"
                >
                  {p}
                </code>
              ))
            ) : (
              <span>none</span>
            )}
          </div>
          {content.csp ? (
            <p className="mt-1.5 break-all font-mono text-[11px] leading-relaxed text-[var(--pg-dim)]">
              <span className="text-foreground/80">CSP:</span> {content.csp}
            </p>
          ) : null}
        </div>
      </div>

      <div className="wb-scroll min-h-0 flex-1 overflow-y-auto px-5 py-3">
        {html ? (
          <pre
            data-mcp-app-html
            className="a2-code whitespace-pre-wrap break-words font-mono text-[12px] leading-[1.65] text-foreground"
            dangerouslySetInnerHTML={{ __html: highlightedHtml }}
          />
        ) : (
          <p className="font-mono text-[12.5px] text-[var(--pg-dim)]">
            {content.resourcePending
              ? "Loading ui:// resource HTML..."
              : "No HTML snapshot captured for this MCP App."}
          </p>
        )}
      </div>
    </div>
  );
}

function BridgeLogView({ log }: { log: McpBridgeMessage[] }) {
  const [expandedId, setExpandedId] = useState<string | null>(null);

  return (
    <div
      data-mcp-inspector="bridge"
      className="flex min-h-0 flex-1 flex-col bg-[var(--pg-surface)]"
    >
      <div className="flex flex-none items-center justify-between border-b border-[var(--pg-line)] bg-[var(--pg-bg)] px-5 py-2.5 font-mono text-[11.5px] text-[var(--pg-dim)]">
        <span>MCP Apps JSON-RPC over postMessage</span>
        <span className="tabular-nums">
          {log.length} {log.length === 1 ? "frame" : "frames"}
        </span>
      </div>
      <div className="wb-scroll min-h-0 flex-1 overflow-y-auto px-4 py-3">
        {log.length === 0 ? (
          <p className="px-1 font-mono text-[12.5px] text-[var(--pg-dim)]">
            Waiting for <code className="text-foreground">ui/initialize</code>{" "}
            from the sandboxed iframe...
          </p>
        ) : (
          <ol className="space-y-1.5 font-mono text-[12px]">
            {log.map((m) => {
              const isGuest = m.direction === "guest->host";
              const open = expandedId === m.id;
              const payloadText =
                m.payload !== undefined ? formatJson(m.payload) : "";
              return (
                <li
                  key={m.id}
                  className="rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)]"
                >
                  <button
                    type="button"
                    aria-expanded={payloadText ? open : undefined}
                    onClick={() =>
                      payloadText && setExpandedId(open ? null : m.id)
                    }
                    className={cn(
                      "flex w-full items-center gap-2 px-2.5 py-2 text-left transition-colors hover:bg-[var(--pg-raised)]",
                      focusRing,
                    )}
                  >
                    <span
                      className={cn(
                        "inline-flex flex-none items-center gap-1 rounded-[4px] border px-1.5 py-0.5 text-[11px]",
                        isGuest
                          ? "border-[var(--wb-blue-line)] bg-[var(--wb-blue-wash)] text-[var(--wb-blue)]"
                          : "border-[var(--wb-violet-line)] bg-[var(--wb-violet-wash)] text-[var(--wb-violet)]",
                      )}
                    >
                      {isGuest ? (
                        <ArrowUpRight className="size-3" aria-hidden />
                      ) : (
                        <ArrowDownLeft className="size-3" aria-hidden />
                      )}
                      {isGuest ? "guest" : "host"}
                    </span>
                    <span className="min-w-0 flex-1 truncate font-medium text-foreground">
                      {m.method}
                    </span>
                    {m.status === "error" ? (
                      <span className="rounded-[4px] border border-red-500/40 bg-red-500/10 px-1.5 py-0.5 text-[11px] text-[var(--wb-red)]">
                        error
                      </span>
                    ) : m.status === "pending" ? (
                      <span className="rounded-[4px] border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-1.5 py-0.5 text-[11px] text-[var(--wb-amber)]">
                        confirm
                      </span>
                    ) : null}
                    <span className="flex-none text-[11px] text-[var(--pg-dim)] tabular-nums">
                      +{m.t} ms
                    </span>
                  </button>
                  {open && payloadText ? (
                    <pre className="wb-scroll max-h-56 overflow-y-auto border-t border-[var(--pg-line)] bg-[var(--pg-surface)] p-2.5 text-[11.5px] leading-relaxed text-muted-foreground">
                      {payloadText}
                    </pre>
                  ) : null}
                </li>
              );
            })}
          </ol>
        )}
      </div>
    </div>
  );
}

function PayloadsView({ app }: { app: McpAppRecord }) {
  const inputJson = formatJson(app.content.toolInput ?? {});
  const resultJson =
    app.content.toolResult !== undefined
      ? formatJson(app.content.toolResult)
      : "";

  return (
    <div
      data-mcp-inspector="payloads"
      className="wb-scroll min-h-0 flex-1 space-y-4 overflow-y-auto bg-[var(--pg-surface)] px-5 py-4"
    >
      <section className="rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)]">
        <div className="flex items-center justify-between border-b border-[var(--pg-line)] px-3.5 py-2">
          <span className="font-mono text-[12px] font-medium text-foreground">
            toolInput · {app.content.toolName}
          </span>
          <CopyCodeButton text={inputJson} label="Copy" />
        </div>
        <pre className="wb-scroll max-h-60 overflow-y-auto p-3.5 font-mono text-[12px] leading-relaxed text-muted-foreground">
          {inputJson || "{}"}
        </pre>
      </section>

      <section className="rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)]">
        <div className="flex items-center justify-between border-b border-[var(--pg-line)] px-3.5 py-2">
          <span className="font-mono text-[12px] font-medium text-foreground">
            toolResult
          </span>
          {resultJson ? <CopyCodeButton text={resultJson} label="Copy" /> : null}
        </div>
        <pre className="wb-scroll max-h-80 overflow-y-auto p-3.5 font-mono text-[12px] leading-relaxed text-muted-foreground">
          {resultJson || "Waiting for MCP tool result..."}
        </pre>
      </section>
    </div>
  );
}
