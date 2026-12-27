"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Dialog as DialogPrimitive } from "radix-ui";
import {
  AlertTriangle,
  ArrowLeft,
  Check,
  ChevronDown,
  ChevronRight,
  Copy,
  Eye,
  EyeOff,
  FileJson,
  Globe,
  Loader2,
  Lock,
  Pencil,
  Plug,
  Plus,
  RefreshCw,
  Terminal,
  Trash2,
  Unlock,
  Wrench,
  X,
  Zap,
} from "lucide-react";
import { copyText } from "@/lib/copy-text";
import {
  addMcpServer,
  deleteMcpServer,
  importMcpJson,
  MCP_MASK_VALUE,
  patchMcpServer,
  reconnectMcpServer,
  testMcpConnection,
  updateMcpServer,
} from "@/lib/mcp-api";
import type {
  McpCatalogScope,
  McpHttpMode,
  McpImportJsonResult,
  McpKeyValueInput,
  McpRegistrySnapshot,
  McpServerSnapshot,
  McpServerUpsertRequest,
  McpTestConnectionResult,
  McpToolInfo,
  McpTransportKind,
} from "@/lib/mcp-api";
import { cn } from "@/lib/utils";
import { focusRing } from "./composer";

type DrawerView = "list" | "form" | "import";

type KeyValueRow = {
  uid: string;
  key: string;
  value: string;
  isSecret: boolean;
  keepExisting: boolean;
  revealed: boolean;
};

let rowCounter = 0;
function nextUid() {
  rowCounter += 1;
  return `kv-${rowCounter}`;
}

const SCOPE_OPTIONS: Array<{ value: McpCatalogScope; label: string }> = [
  { value: "all", label: "All catalogs" },
  { value: "playground", label: "UI Playground" },
  { value: "code-analyzer", label: "Code Analyzer" },
];

const HTTP_MODE_OPTIONS: Array<{ value: McpHttpMode; label: string }> = [
  { value: "auto", label: "Auto-detect (Streamable HTTP / SSE)" },
  { value: "streamableHttp", label: "Streamable HTTP" },
  { value: "sse", label: "Legacy SSE" },
];

const IMPORT_PLACEHOLDER = `{
  "mcpServers": {
    "github": {
      "url": "https://api.githubcopilot.com/mcp/",
      "headers": {
        "Authorization": "Bearer \${GITHUB_TOKEN}"
      }
    },
    "filesystem": {
      "command": "npx",
      "args": ["-y", "@modelcontextprotocol/server-filesystem", "."]
    }
  }
}`;

const inputCls =
  "h-8 w-full rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 text-[12.5px] text-foreground outline-none placeholder:text-[var(--pg-faint)] focus:border-[var(--wb-violet-ring)] focus:shadow-[0_0_0_2px_var(--wb-violet-wash)]";

const selectCls =
  "h-8 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2 text-[12px] text-foreground outline-none focus:border-[var(--wb-violet-ring)] focus:shadow-[0_0_0_2px_var(--wb-violet-wash)]";

function statusStyle(status: McpServerSnapshot["status"]): {
  dot: string;
  badge: string;
  label: string;
} {
  switch (status) {
    case "ready":
      return {
        dot: "bg-[var(--pg-fixed)]",
        badge:
          "border-[color-mix(in_srgb,var(--pg-fixed)_38%,transparent)] bg-[color-mix(in_srgb,var(--pg-fixed)_10%,transparent)] text-[var(--pg-fixed)]",
        label: "connected",
      };
    case "connecting":
      return {
        dot: "bg-[var(--wb-amber)] wb-pulse",
        badge:
          "border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] text-[var(--wb-amber)]",
        label: "connecting",
      };
    case "error":
      return {
        dot: "bg-[var(--wb-red)]",
        badge:
          "border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] text-[var(--wb-red)]",
        label: "error",
      };
    case "disconnected":
      return {
        dot: "bg-[var(--wb-amber)]",
        badge:
          "border-[var(--pg-line)] bg-[var(--pg-surface)] text-[var(--pg-dim)]",
        label: "disconnected",
      };
    default:
      return {
        dot: "bg-[var(--pg-faint)]",
        badge:
          "border-[var(--pg-line)] bg-[var(--pg-surface)] text-[var(--pg-faint)]",
        label: "disabled",
      };
  }
}

function originLabel(origin: McpServerSnapshot["origin"]): string {
  switch (origin) {
    case "builtIn":
      return "built-in";
    case "seeded":
      return "seeded";
    default:
      return "custom";
  }
}

function ToolBadges({ tool }: { tool: McpToolInfo }) {
  return (
    <span className="inline-flex flex-wrap items-center gap-1">
      {tool.uiResourceUri ? (
        <>
          <span
            data-mcp-app-badge
            className="rounded-[4px] border border-[var(--wb-blue-line)] bg-[var(--wb-blue-wash)] px-1.5 py-0 font-mono text-[11px] font-medium text-[var(--wb-blue)]"
            title="UI-backed MCP App tool (SEP-1865)"
          >
            MCP App
          </span>
          <code
            data-mcp-app-uri
            className="max-w-[240px] truncate rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-1.5 py-0 font-mono text-[11px] text-[var(--pg-dim)]"
            title={tool.uiResourceUri}
          >
            {tool.uiResourceUri}
          </code>
        </>
      ) : null}
      {tool.isDryRunPreview ? (
        <span className="rounded-[4px] border border-[var(--wb-violet-line)] bg-[var(--wb-violet-wash)] px-1.5 py-0 font-mono text-[11px] text-[var(--wb-violet)]">
          dry-run
        </span>
      ) : null}
      {tool.readOnlyHint === true ? (
        <span className="rounded-[4px] border border-[color-mix(in_srgb,var(--pg-fixed)_38%,transparent)] bg-[color-mix(in_srgb,var(--pg-fixed)_10%,transparent)] px-1.5 py-0 font-mono text-[11px] text-[var(--pg-fixed)]">
          read-only
        </span>
      ) : null}
      {tool.destructiveHint === true ? (
        <span className="rounded-[4px] border border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] px-1.5 py-0 font-mono text-[11px] text-[var(--wb-red)]">
          destructive
        </span>
      ) : null}
      {tool.idempotentHint === true && tool.readOnlyHint !== true ? (
        <span className="rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-1.5 py-0 font-mono text-[11px] text-[var(--pg-dim)]">
          idempotent
        </span>
      ) : null}
      {tool.openWorldHint === true ? (
        <span className="rounded-[4px] border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-1.5 py-0 font-mono text-[11px] text-[var(--wb-amber)]">
          open-world
        </span>
      ) : null}
    </span>
  );
}

function KeyValueEditor({
  label,
  keyPlaceholder,
  valuePlaceholder,
  rows,
  onChange,
  hint,
}: {
  label: string;
  keyPlaceholder: string;
  valuePlaceholder: string;
  rows: KeyValueRow[];
  onChange: (next: KeyValueRow[]) => void;
  hint: string;
}) {
  const updateRow = (uid: string, patch: Partial<KeyValueRow>) => {
    onChange(rows.map((r) => (r.uid === uid ? { ...r, ...patch } : r)));
  };

  return (
    <div className="space-y-1.5">
      <div className="flex items-center justify-between gap-2">
        <label className="text-[12px] font-medium text-foreground">
          {label}
        </label>
        <button
          type="button"
          onClick={() =>
            onChange([
              ...rows,
              {
                uid: nextUid(),
                key: "",
                value: "",
                isSecret: false,
                keepExisting: false,
                revealed: false,
              },
            ])
          }
          className={cn(
            "inline-flex items-center gap-1 rounded-[6px] border border-[var(--pg-line)] px-2 py-0.5 text-[11.5px] font-medium text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground",
            focusRing,
          )}
        >
          <Plus className="size-3" aria-hidden />
          Add
        </button>
      </div>
      {rows.length === 0 ? (
        <p className="text-[11.5px] text-[var(--pg-faint)]">{hint}</p>
      ) : (
        <div className="space-y-1.5">
          {rows.map((row) => (
            <div key={row.uid} className="flex items-center gap-1.5">
              <input
                type="text"
                value={row.key}
                onChange={(e) => updateRow(row.uid, { key: e.target.value })}
                placeholder={keyPlaceholder}
                aria-label={`${label} key`}
                className={cn(inputCls, "w-[38%] flex-none font-mono text-[12px]")}
              />
              {row.keepExisting ? (
                <div className="flex h-8 flex-1 items-center justify-between gap-2 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 text-[12px] text-[var(--pg-dim)]">
                  <span className="font-mono">{MCP_MASK_VALUE} (saved)</span>
                  <button
                    type="button"
                    onClick={() =>
                      updateRow(row.uid, {
                        keepExisting: false,
                        value: "",
                        revealed: false,
                      })
                    }
                    className={cn(
                      "rounded-[4px] px-1 text-[11px] font-medium text-foreground underline-offset-2 hover:underline",
                      focusRing,
                    )}
                  >
                    Replace
                  </button>
                </div>
              ) : (
                <div className="relative flex flex-1 items-center">
                  <input
                    type={row.isSecret && !row.revealed ? "password" : "text"}
                    value={row.value}
                    onChange={(e) =>
                      updateRow(row.uid, { value: e.target.value })
                    }
                    placeholder={valuePlaceholder}
                    aria-label={`${label} value`}
                    className={cn(inputCls, "pr-7 font-mono text-[12px]")}
                  />
                  {row.isSecret ? (
                    <button
                      type="button"
                      onClick={() =>
                        updateRow(row.uid, { revealed: !row.revealed })
                      }
                      aria-label={row.revealed ? "Hide secret" : "Reveal secret"}
                      title={row.revealed ? "Hide value" : "Show value"}
                      className={cn(
                        "absolute right-1.5 inline-flex size-6 items-center justify-center rounded-[4px] text-[var(--pg-dim)] hover:text-foreground",
                        focusRing,
                      )}
                    >
                      {row.revealed ? (
                        <EyeOff className="size-3.5" aria-hidden />
                      ) : (
                        <Eye className="size-3.5" aria-hidden />
                      )}
                    </button>
                  ) : null}
                </div>
              )}
              <button
                type="button"
                onClick={() =>
                  updateRow(row.uid, { isSecret: !row.isSecret })
                }
                aria-label={
                  row.isSecret ? "Unmark as secret" : "Mark as secret"
                }
                title={
                  row.isSecret
                    ? "Masked as secret in API responses"
                    : "Mark as secret"
                }
                className={cn(
                  "inline-flex size-8 flex-none items-center justify-center rounded-[6px] border transition-colors",
                  row.isSecret
                    ? "border-[var(--wb-violet-line)] bg-[var(--wb-violet-wash)] text-[var(--wb-violet)]"
                    : "border-[var(--pg-line)] text-[var(--pg-dim)] hover:text-foreground",
                  focusRing,
                )}
              >
                {row.isSecret ? (
                  <Lock className="size-3.5" aria-hidden />
                ) : (
                  <Unlock className="size-3.5" aria-hidden />
                )}
              </button>
              <button
                type="button"
                onClick={() => onChange(rows.filter((r) => r.uid !== row.uid))}
                aria-label="Remove entry"
                title="Remove"
                className={cn(
                  "inline-flex size-8 flex-none items-center justify-center rounded-[6px] text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-[var(--wb-red)]",
                  focusRing,
                )}
              >
                <Trash2 className="size-3.5" aria-hidden />
              </button>
            </div>
          ))}
          <p className="text-[11px] text-[var(--pg-faint)]">{hint}</p>
        </div>
      )}
    </div>
  );
}

function toKeyValueInputs(rows: KeyValueRow[]): McpKeyValueInput[] {
  return rows
    .filter((r) => r.key.trim().length > 0)
    .map((r) => ({
      key: r.key.trim(),
      value: r.keepExisting ? MCP_MASK_VALUE : r.value,
      isSecret: r.isSecret,
      keepExisting: r.keepExisting,
    }));
}

function formatConfigPath(raw: string): string {
  const localAppData = raw.replace(
    /^[A-Za-z]:\\Users\\[^\\]+\\AppData\\Local\\/i,
    "%LOCALAPPDATA%\\",
  );
  if (localAppData !== raw) return localAppData;
  const winHome = raw.replace(/^[A-Za-z]:\\Users\\[^\\]+\\/i, "~\\");
  if (winHome !== raw) return winHome;
  return raw.replace(/^\/(?:Users|home)\/[^/]+\//i, "~/");
}

function EnvDisabledFlagButton() {
  const [copied, setCopied] = useState(false);
  return (
    <button
      type="button"
      onClick={() => {
        void copyText("CODE_ANALYZER_ENABLED=true").then((ok) => {
          if (!ok) return;
          setCopied(true);
          setTimeout(() => setCopied(false), 1500);
        });
      }}
      data-mcp-copy-glider-flag
      className={cn(
        "mt-1.5 inline-flex h-7 max-[899px]:h-11 items-center gap-1.5 rounded-[6px] border border-[var(--wb-amber-line)] bg-[var(--pg-panel)] px-2.5 font-mono text-[11.5px] font-medium text-foreground transition-colors hover:bg-[var(--pg-raised)]",
        focusRing,
      )}
    >
      {copied ? (
        <Check className="size-3 text-[var(--pg-fixed)]" aria-hidden />
      ) : (
        <Copy className="size-3 text-[var(--pg-dim)]" aria-hidden />
      )}
      <span>{copied ? "Copied" : "CODE_ANALYZER_ENABLED=true"}</span>
    </button>
  );
}

/**
 * Modal drawer for managing Playground MCP servers:
 * - Built-in Glider Roslyn MCP, appsettings-seeded servers, and user-configured servers
 * - Per-server enable/disable, catalog scope, reconnect, instructions, and per-tool allow/deny checkboxes
 * - Structured Add/Edit form for stdio and HTTP/SSE servers with secret masking and Test Connection
 * - Paste-JSON bulk importer supporting Claude Desktop / Cursor / VS Code mcpServers format
 */
export function McpDrawer({
  open,
  onOpenChange,
  registry,
  onRegistryChange,
  onRefreshRegistry,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  registry: McpRegistrySnapshot | null;
  onRegistryChange: (next: McpRegistrySnapshot) => void;
  onRefreshRegistry: () => Promise<void>;
}) {
  const [view, setView] = useState<DrawerView>("list");
  const [busyId, setBusyId] = useState<string | null>(null);
  const [refreshing, setRefreshing] = useState(false);
  const [bannerError, setBannerError] = useState<string | null>(null);
  const [expandedTools, setExpandedTools] = useState<Record<string, boolean>>(
    {},
  );
  const [toolSearch, setToolSearch] = useState<Record<string, string>>({});
  const [confirmDeleteId, setConfirmDeleteId] = useState<string | null>(null);
  const [editingInstructionsId, setEditingInstructionsId] = useState<
    string | null
  >(null);
  const [instructionsDraft, setInstructionsDraft] = useState("");

  // Add / Edit form state
  const [editingServer, setEditingServer] = useState<McpServerSnapshot | null>(
    null,
  );
  const [formName, setFormName] = useState("");
  const [formTransport, setFormTransport] = useState<McpTransportKind>("http");
  const [formHttpMode, setFormHttpMode] = useState<McpHttpMode>("auto");
  const [formScope, setFormScope] = useState<McpCatalogScope>("all");
  const [formEnabled, setFormEnabled] = useState(true);
  const [formCommand, setFormCommand] = useState("");
  const [formArgs, setFormArgs] = useState<string[]>([]);
  const [formWorkingDir, setFormWorkingDir] = useState("");
  const [formEnv, setFormEnv] = useState<KeyValueRow[]>([]);
  const [formUrl, setFormUrl] = useState("");
  const [formHeaders, setFormHeaders] = useState<KeyValueRow[]>([]);
  const [formInstructions, setFormInstructions] = useState("");
  const [formSaving, setFormSaving] = useState(false);
  const [formTesting, setFormTesting] = useState(false);
  const [testResult, setTestResult] = useState<McpTestConnectionResult | null>(
    null,
  );

  // Import JSON state
  const [importText, setImportText] = useState("");
  const [importScope, setImportScope] = useState<McpCatalogScope>("all");
  const [importConflict, setImportConflict] = useState<"skip" | "overwrite">(
    "skip",
  );
  const [importBusy, setImportBusy] = useState(false);
  const [importResult, setImportResult] = useState<McpImportJsonResult | null>(
    null,
  );

  const closeBtn = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!open) return;
    setBannerError(null);
    setConfirmDeleteId(null);
  }, [open, view]);

  const handleRefresh = useCallback(async () => {
    setRefreshing(true);
    setBannerError(null);
    try {
      await onRefreshRegistry();
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to refresh MCP servers.",
      );
    } finally {
      setRefreshing(false);
    }
  }, [onRefreshRegistry]);

  const openAddForm = () => {
    setEditingServer(null);
    setFormName("");
    setFormTransport(registry?.allowStdio === false ? "http" : "stdio");
    setFormHttpMode("auto");
    setFormScope("all");
    setFormEnabled(true);
    setFormCommand("");
    setFormArgs([]);
    setFormWorkingDir("");
    setFormEnv([]);
    setFormUrl("");
    setFormHeaders([]);
    setFormInstructions("");
    setTestResult(null);
    setBannerError(null);
    setView("form");
  };

  const openEditForm = (server: McpServerSnapshot) => {
    setEditingServer(server);
    setFormName(server.name);
    setFormTransport(server.transport);
    setFormHttpMode(server.httpMode);
    setFormScope(server.catalogScope);
    setFormEnabled(server.enabled);
    setFormCommand(server.command ?? "");
    setFormArgs([...(server.args ?? [])]);
    setFormWorkingDir(server.workingDirectory ?? "");
    setFormEnv(
      (server.env ?? []).map((e) => ({
        uid: nextUid(),
        key: e.key,
        value: e.isSecret ? "" : e.value,
        isSecret: e.isSecret,
        keepExisting: e.isSecret && e.hasValue,
        revealed: false,
      })),
    );
    setFormUrl(server.url ?? "");
    setFormHeaders(
      (server.headers ?? []).map((h) => ({
        uid: nextUid(),
        key: h.key,
        value: h.isSecret ? "" : h.value,
        isSecret: h.isSecret,
        keepExisting: h.isSecret && h.hasValue,
        revealed: false,
      })),
    );
    setFormInstructions(server.instructions ?? "");
    setTestResult(null);
    setBannerError(null);
    setView("form");
  };

  const openImportView = () => {
    setImportResult(null);
    setBannerError(null);
    setView("import");
  };

  const buildFormPayload = (): McpServerUpsertRequest => ({
    name: formName.trim(),
    transport: formTransport,
    httpMode: formHttpMode,
    enabled: formEnabled,
    catalogScope: formScope,
    command: formTransport === "stdio" ? formCommand.trim() : null,
    args:
      formTransport === "stdio"
        ? formArgs.map((a) => a.trim()).filter(Boolean)
        : [],
    workingDirectory:
      formTransport === "stdio" && formWorkingDir.trim()
        ? formWorkingDir.trim()
        : null,
    env: formTransport === "stdio" ? toKeyValueInputs(formEnv) : [],
    url: formTransport === "http" ? formUrl.trim() : null,
    headers: formTransport === "http" ? toKeyValueInputs(formHeaders) : [],
    instructions: formInstructions.trim() || null,
  });

  const handleTestConnection = async () => {
    setFormTesting(true);
    setTestResult(null);
    setBannerError(null);
    try {
      const result = await testMcpConnection(
        buildFormPayload(),
        editingServer?.id,
      );
      setTestResult(result);
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Connection test failed.",
      );
    } finally {
      setFormTesting(false);
    }
  };

  const handleSaveForm = async (e: React.FormEvent) => {
    e.preventDefault();
    setFormSaving(true);
    setBannerError(null);
    try {
      const payload = buildFormPayload();
      const res = editingServer
        ? await updateMcpServer(editingServer.id, payload)
        : await addMcpServer(payload);
      if (res.registry) onRegistryChange(res.registry);
      else await onRefreshRegistry();
      setView("list");
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to save MCP server.",
      );
    } finally {
      setFormSaving(false);
    }
  };

  const handlePatchServer = async (
    server: McpServerSnapshot,
    patch: Parameters<typeof patchMcpServer>[1],
  ) => {
    setBusyId(server.id);
    setBannerError(null);
    try {
      const res = await patchMcpServer(server.id, patch);
      if (res.registry) onRegistryChange(res.registry);
      else await onRefreshRegistry();
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to update MCP server.",
      );
    } finally {
      setBusyId(null);
    }
  };

  const handleToggleTool = async (
    server: McpServerSnapshot,
    toolName: string,
    nextEnabled: boolean,
  ) => {
    const disabled = new Set(
      server.tools.filter((t) => !t.enabled).map((t) => t.name),
    );
    if (nextEnabled) disabled.delete(toolName);
    else disabled.add(toolName);
    await handlePatchServer(server, { disabledTools: [...disabled] });
  };

  const handleSetAllTools = async (
    server: McpServerSnapshot,
    enableAll: boolean,
  ) => {
    const disabledTools = enableAll ? [] : server.tools.map((t) => t.name);
    await handlePatchServer(server, { disabledTools });
  };

  const handleReconnect = async (server: McpServerSnapshot) => {
    setBusyId(server.id);
    setBannerError(null);
    try {
      const res = await reconnectMcpServer(server.id);
      if (res.registry) onRegistryChange(res.registry);
      else await onRefreshRegistry();
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to reconnect MCP server.",
      );
    } finally {
      setBusyId(null);
    }
  };

  const handleDelete = async (server: McpServerSnapshot) => {
    setBusyId(server.id);
    setBannerError(null);
    try {
      const res = await deleteMcpServer(server.id);
      if (res.registry) onRegistryChange(res.registry);
      else await onRefreshRegistry();
      setConfirmDeleteId(null);
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to delete MCP server.",
      );
    } finally {
      setBusyId(null);
    }
  };

  const handleImportPreview = async () => {
    setImportBusy(true);
    setBannerError(null);
    try {
      const res = await importMcpJson({
        json: importText,
        conflictMode: "preview",
        defaultCatalogScope: importScope,
      });
      setImportResult(res);
      if (!res.ok && res.error) setBannerError(res.error);
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to preview JSON.",
      );
    } finally {
      setImportBusy(false);
    }
  };

  const handleImportCommit = async () => {
    setImportBusy(true);
    setBannerError(null);
    try {
      const res = await importMcpJson({
        json: importText,
        conflictMode: importConflict,
        defaultCatalogScope: importScope,
      });
      setImportResult(res);
      if (!res.ok) {
        if (res.error) setBannerError(res.error);
        return;
      }
      if (res.registry) onRegistryChange(res.registry);
      else await onRefreshRegistry();
      setImportText("");
      setImportResult(null);
      setView("list");
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to import MCP servers.",
      );
    } finally {
      setImportBusy(false);
    }
  };

  const summary = useMemo(() => {
    const servers = registry?.servers ?? [];
    const connected = servers.filter((s) => s.status === "ready").length;
    const tools = servers
      .filter((s) => s.enabled && s.status === "ready")
      .reduce((sum, s) => sum + s.enabledToolCount, 0);
    return { total: servers.length, connected, tools };
  }, [registry]);

  const openerRef = useRef<HTMLElement | null>(null);
  const prevOpenRef = useRef(false);
  if (open && !prevOpenRef.current && typeof document !== "undefined") {
    const activeEl = document.activeElement;
    openerRef.current =
      activeEl instanceof HTMLElement && activeEl !== document.body
        ? activeEl
        : null;
  }
  prevOpenRef.current = open;

  const portalContainer =
    typeof document !== "undefined"
      ? (document.querySelector<HTMLElement>(".pg-root") ?? undefined)
      : undefined;

  return (
    <DialogPrimitive.Root open={open} onOpenChange={onOpenChange}>
      <DialogPrimitive.Portal container={portalContainer}>
        <DialogPrimitive.Overlay className="wb-backdrop fixed inset-0 z-50 bg-black/45 backdrop-blur-[2px]" />
        <DialogPrimitive.Content
          data-mcp-drawer
          tabIndex={-1}
          onOpenAutoFocus={(e) => {
            e.preventDefault();
            (e.currentTarget as HTMLElement).focus();
          }}
          onCloseAutoFocus={(e) => {
            const target = openerRef.current;
            openerRef.current = null;
            if (target?.isConnected) {
              e.preventDefault();
              target.focus();
            }
          }}
          onEscapeKeyDown={(e) => {
            if (view !== "list") {
              e.preventDefault();
              setView("list");
              setBannerError(null);
            }
          }}
          className="wb-dialog fixed left-1/2 top-1/2 z-50 flex max-h-[min(86vh,780px)] w-[calc(100vw-2rem)] max-w-[860px] -translate-x-1/2 -translate-y-1/2 flex-col overflow-hidden rounded-[10px] border border-[var(--pg-line-strong)] bg-[var(--pg-bg)] text-foreground shadow-[0_24px_60px_-20px_var(--pg-shadow)] outline-none max-[639px]:w-[calc(100vw-1rem)]"
        >
          {/* Header */}
          <header className="flex flex-none flex-wrap items-center justify-between gap-x-3 gap-y-2.5 border-b border-[var(--pg-line)] bg-[var(--pg-panel)] px-5 py-3.5 max-[639px]:px-4 max-[639px]:py-3">
            <div className="flex min-w-0 flex-1 items-center gap-2.5">
              {view !== "list" ? (
                <button
                  type="button"
                  onClick={() => {
                    setView("list");
                    setBannerError(null);
                  }}
                  aria-label="Back to server list"
                  className={cn(
                    "inline-flex size-8 flex-none items-center justify-center rounded-[6px] border border-[var(--pg-line)] text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-foreground",
                    focusRing,
                  )}
                >
                  <ArrowLeft className="size-4" aria-hidden />
                </button>
              ) : (
                <span className="flex size-8 flex-none items-center justify-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] text-[var(--pg-dim)]">
                  <Plug className="size-4" aria-hidden />
                </span>
              )}
              <div className="min-w-0">
                <DialogPrimitive.Title
                  id="mcp-drawer-title"
                  className="truncate font-display text-[15px] font-semibold tracking-[-0.01em]"
                >
                  {view === "list"
                    ? "MCP Servers"
                    : view === "import"
                      ? "Import MCP JSON"
                      : editingServer
                        ? `Edit ${editingServer.name}`
                        : "Add MCP Server"}
                </DialogPrimitive.Title>
                <DialogPrimitive.Description
                  className={cn(
                    "truncate text-[var(--pg-dim)]",
                    view === "list" ? "font-mono text-[11.5px] tabular-nums" : "text-[12px]",
                  )}
                >
                  {view === "list"
                    ? `${summary.connected}/${summary.total} connected · ${summary.tools} active tools`
                    : view === "import"
                      ? "Paste standard mcpServers JSON (Claude Desktop, Cursor, or VS Code format)"
                      : "Connect a local stdio or remote Streamable HTTP / SSE MCP server"}
                </DialogPrimitive.Description>
              </div>
            </div>

          <button
            ref={closeBtn}
            type="button"
            onClick={() => onOpenChange(false)}
            aria-label="Close MCP servers drawer"
            className={cn(
              "order-2 inline-flex size-8 max-[899px]:size-11 flex-none items-center justify-center rounded-[6px] text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-foreground sm:order-3",
              focusRing,
            )}
          >
            <X className="size-4" aria-hidden />
          </button>

          {view === "list" ? (
            <div className="order-3 flex w-full items-center justify-end gap-1.5 sm:order-2 sm:w-auto sm:flex-none">
              <button
                type="button"
                onClick={() => void handleRefresh()}
                disabled={refreshing}
                title="Refresh status"
                aria-label="Refresh MCP servers"
                className={cn(
                  "inline-flex size-8 max-[899px]:size-11 items-center justify-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:bg-[var(--pg-raised)] hover:text-foreground disabled:opacity-50",
                  focusRing,
                )}
              >
                <RefreshCw
                  className={cn("size-3.5", refreshing && "animate-spin")}
                  aria-hidden
                />
              </button>
              <button
                type="button"
                onClick={openImportView}
                data-mcp-import-open
                className={cn(
                  "inline-flex h-8 max-[899px]:h-11 items-center gap-1.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 text-[12px] font-medium text-foreground transition-colors hover:border-[var(--pg-line-strong)] hover:bg-[var(--pg-raised)]",
                  focusRing,
                )}
              >
                <FileJson className="size-3.5 text-[var(--pg-dim)]" aria-hidden />
                <span>Import JSON</span>
              </button>
              <button
                type="button"
                onClick={openAddForm}
                data-mcp-add-open
                className={cn(
                  "inline-flex h-8 max-[899px]:h-11 items-center gap-1.5 rounded-[6px] bg-primary px-3 text-[12px] font-medium text-primary-foreground transition-opacity hover:opacity-90",
                  focusRing,
                )}
              >
                <Plus className="size-3.5" aria-hidden />
                Add server
              </button>
            </div>
          ) : null}
        </header>

        {/* Body */}
        <div className="wb-scroll flex-1 overflow-y-auto px-5 py-4">
          {bannerError ? (
            <div
              role="alert"
              className="mb-4 flex items-start gap-2 rounded-[8px] border border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] px-3.5 py-2.5 text-[12.5px] text-[var(--wb-red)]"
            >
              <AlertTriangle className="mt-0.5 size-4 flex-none" aria-hidden />
              <span className="min-w-0 flex-1 break-words">{bannerError}</span>
              <button
                type="button"
                onClick={() => setBannerError(null)}
                aria-label="Dismiss error"
                className={cn(
                  "flex-none rounded-[4px] opacity-75 hover:opacity-100",
                  focusRing,
                )}
              >
                <X className="size-3.5" />
              </button>
            </div>
          ) : null}

          {view === "list" ? (
            <div className="space-y-3">
              {registry && !registry.allowStdio ? (
                <div className="flex items-start gap-2 rounded-[8px] border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-3.5 py-2.5 text-[12px] text-[var(--wb-amber)]">
                  <AlertTriangle className="mt-0.5 size-3.5 flex-none" aria-hidden />
                  <span>
                    Local <code className="font-mono">stdio</code> MCP servers
                    are disabled by{" "}
                    <code className="font-mono">
                      PLAYGROUND_MCP_ALLOW_STDIO=false
                    </code>
                    . Remote HTTP / SSE servers remain available.
                  </span>
                </div>
              ) : null}

              {!registry ? (
                <div className="flex items-center justify-center gap-2 py-12 text-[13px] text-[var(--pg-dim)]">
                  <Loader2 className="size-4 animate-spin" aria-hidden />
                  Loading MCP servers...
                </div>
              ) : (
                registry.servers.map((server) => {
                  const st = statusStyle(server.status);
                  const isBusy = busyId === server.id;
                  const envDisabled =
                    server.id === "glider" &&
                    server.status === "disabled" &&
                    (server.statusMessage?.includes("CODE_ANALYZER_ENABLED") ??
                      false);
                  const effectivelyEnabled = server.enabled && !envDisabled;
                  const toolsOpen = !!expandedTools[server.id];
                  const q = (toolSearch[server.id] ?? "").trim().toLowerCase();
                  const visibleTools = q
                    ? server.tools.filter(
                        (t) =>
                          t.name.toLowerCase().includes(q) ||
                          (t.description ?? "").toLowerCase().includes(q),
                      )
                    : server.tools;
                  const targetSummary =
                    server.id === "glider"
                      ? server.workspaceSummary ||
                        "Managed by Glider workspace switcher (read-only + dry-run previews)"
                      : server.id === "mcp-apps-demo"
                        ? "Built-in Weather MCP Apps demo (in-process MCP server)"
                        : server.transport === "http"
                          ? server.url || "Remote HTTP endpoint"
                          : [server.command, ...(server.args ?? [])]
                              .filter(Boolean)
                              .join(" ");

                  return (
                    <article
                      key={server.id}
                      data-mcp-server={server.id}
                      className="rounded-[10px] border border-[var(--pg-line)] bg-[var(--pg-panel)]"
                    >
                      <div className="space-y-2.5 p-3.5">
                        {/* Top row: identity + status + enable switch */}
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <div className="flex min-w-0 flex-wrap items-center gap-2">
                            <span
                              aria-hidden
                              className={cn(
                                "size-2 flex-none rounded-full",
                                st.dot,
                              )}
                            />
                            <h3 className="truncate text-[13.5px] font-semibold text-foreground">
                              {server.name}
                            </h3>
                            <span className="rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-1.5 py-0 font-mono text-[10.5px] text-[var(--pg-dim)]">
                              {originLabel(server.origin)}
                            </span>
                            <span className="inline-flex items-center gap-1 rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-1.5 py-0 font-mono text-[10.5px] text-[var(--pg-dim)]">
                              {server.transport === "http" ? (
                                <Globe className="size-2.5" aria-hidden />
                              ) : (
                                <Terminal className="size-2.5" aria-hidden />
                              )}
                              {server.id === "mcp-apps-demo"
                                ? "in-process"
                                : server.transport === "http"
                                  ? server.httpMode === "sse"
                                    ? "sse"
                                    : "http"
                                  : "stdio"}
                            </span>
                            <span
                              className={cn(
                                "rounded-[4px] border px-1.5 py-0 font-mono text-[10.5px]",
                                st.badge,
                              )}
                            >
                              {st.label}
                            </span>
                          </div>

                          <div className="flex flex-none items-center gap-2">
                            <label className="sr-only" htmlFor={`scope-${server.id}`}>
                              Catalog scope for {server.name}
                            </label>
                            <select
                              id={`scope-${server.id}`}
                              value={server.catalogScope}
                              disabled={isBusy || envDisabled}
                              onChange={(e) =>
                                void handlePatchServer(server, {
                                  catalogScope: e.target
                                    .value as McpCatalogScope,
                                })
                              }
                              className={cn(
                                selectCls,
                                "h-7 max-[899px]:h-11 text-[11.5px] disabled:opacity-45",
                              )}
                              title={
                                envDisabled
                                  ? "Disabled via CODE_ANALYZER_ENABLED=false"
                                  : "Which Playground catalogs receive this server's tools"
                              }
                            >
                              {SCOPE_OPTIONS.map((opt) => (
                                <option key={opt.value} value={opt.value}>
                                  {opt.label}
                                </option>
                              ))}
                            </select>

                            <button
                              type="button"
                              role="switch"
                              aria-checked={effectivelyEnabled}
                              aria-label={
                                envDisabled
                                  ? `${server.name} is disabled via CODE_ANALYZER_ENABLED=false`
                                  : `${effectivelyEnabled ? "Disable" : "Enable"} ${server.name}`
                              }
                              title={
                                envDisabled
                                  ? "Disabled via CODE_ANALYZER_ENABLED=false"
                                  : undefined
                              }
                              disabled={isBusy || envDisabled}
                              onClick={() =>
                                void handlePatchServer(server, {
                                  enabled: !server.enabled,
                                })
                              }
                              className={cn(
                                "inline-flex flex-none items-center justify-center rounded-[6px] disabled:opacity-60 max-[899px]:size-11",
                                focusRing,
                              )}
                            >
                              <span
                                aria-hidden
                                className={cn(
                                  "relative inline-flex h-5 w-9 flex-none items-center rounded-full border transition-colors",
                                  effectivelyEnabled
                                    ? "border-primary bg-primary"
                                    : "border-[var(--pg-line-strong)] bg-[var(--pg-surface)]",
                                )}
                              >
                                <span
                                  className={cn(
                                    "inline-block size-3.5 rounded-full shadow transition-transform",
                                    effectivelyEnabled
                                      ? "translate-x-[17px] bg-background"
                                      : "translate-x-[2px] bg-[var(--pg-dim)]",
                                  )}
                                />
                              </span>
                            </button>
                          </div>
                        </div>

                        {/* Target summary & action buttons */}
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <p className="min-w-0 flex-1 truncate font-mono text-[11.5px] text-[var(--pg-dim)]">
                            {targetSummary}
                          </p>
                          <div className="flex flex-none items-center gap-1">
                            <button
                              type="button"
                              disabled={isBusy || !effectivelyEnabled}
                              onClick={() => void handleReconnect(server)}
                              title={
                                envDisabled
                                  ? "Disabled via CODE_ANALYZER_ENABLED=false"
                                  : "Reconnect and rediscover tools"
                              }
                              className={cn(
                                "inline-flex h-7 max-[899px]:h-11 max-[899px]:px-3 items-center gap-1 rounded-[6px] border border-[var(--pg-line)] px-2 text-[11.5px] font-medium text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground disabled:opacity-45",
                                focusRing,
                              )}
                            >
                              <RefreshCw
                                className={cn(
                                  "size-3",
                                  isBusy && "animate-spin",
                                )}
                                aria-hidden
                              />
                              Reconnect
                            </button>
                            {server.origin === "user" ? (
                              <button
                                type="button"
                                disabled={isBusy}
                                onClick={() => openEditForm(server)}
                                title="Edit server configuration"
                                className={cn(
                                  "inline-flex h-7 max-[899px]:h-11 max-[899px]:px-3 items-center gap-1 rounded-[6px] border border-[var(--pg-line)] px-2 text-[11.5px] font-medium text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground disabled:opacity-45",
                                  focusRing,
                                )}
                              >
                                <Pencil className="size-3" aria-hidden />
                                Edit
                              </button>
                            ) : (
                              <button
                                type="button"
                                disabled={isBusy || envDisabled}
                                onClick={() => {
                                  if (editingInstructionsId === server.id) {
                                    setEditingInstructionsId(null);
                                  } else {
                                    setEditingInstructionsId(server.id);
                                    setInstructionsDraft(
                                      server.instructions ?? "",
                                    );
                                  }
                                }}
                                title={
                                  envDisabled
                                    ? "Disabled via CODE_ANALYZER_ENABLED=false"
                                    : "Edit agent instructions for this server"
                                }
                                className={cn(
                                  "inline-flex h-7 max-[899px]:h-11 max-[899px]:px-3 items-center gap-1 rounded-[6px] border border-[var(--pg-line)] px-2 text-[11.5px] font-medium text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground disabled:opacity-45",
                                  focusRing,
                                )}
                              >
                                <Pencil className="size-3" aria-hidden />
                                Instructions
                              </button>
                            )}
                            {server.origin === "user" ? (
                              confirmDeleteId === server.id ? (
                                <span className="inline-flex items-center gap-1">
                                  <button
                                    type="button"
                                    disabled={isBusy}
                                    onClick={() => void handleDelete(server)}
                                    className={cn(
                                      "inline-flex h-7 max-[899px]:h-11 items-center rounded-[6px] border border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] px-2 text-[11.5px] font-medium text-[var(--wb-red)] hover:opacity-90",
                                      focusRing,
                                    )}
                                  >
                                    Confirm
                                  </button>
                                  <button
                                    type="button"
                                    onClick={() => setConfirmDeleteId(null)}
                                    className={cn(
                                      "inline-flex h-7 max-[899px]:h-11 items-center rounded-[6px] border border-[var(--pg-line)] px-1.5 text-[11.5px] text-[var(--pg-dim)] hover:text-foreground",
                                      focusRing,
                                    )}
                                  >
                                    Cancel
                                  </button>
                                </span>
                              ) : (
                                <button
                                  type="button"
                                  disabled={isBusy}
                                  onClick={() => setConfirmDeleteId(server.id)}
                                  aria-label={`Delete ${server.name}`}
                                  title="Delete server"
                                  className={cn(
                                    "inline-flex size-7 max-[899px]:size-11 items-center justify-center rounded-[6px] border border-[var(--pg-line)] text-[var(--pg-dim)] transition-colors hover:border-[var(--wb-red-line)] hover:text-[var(--wb-red)] disabled:opacity-45",
                                    focusRing,
                                  )}
                                >
                                  <Trash2 className="size-3" aria-hidden />
                                </button>
                              )
                            ) : null}
                          </div>
                        </div>

                        {/* Status error / message */}
                        {server.status === "error" && server.statusMessage ? (
                          <div className="rounded-[6px] border border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] px-2.5 py-1.5 font-mono text-[11.5px] text-[var(--wb-red)]">
                            {server.statusMessage}
                          </div>
                        ) : server.status !== "ready" &&
                          server.statusMessage ? (
                          <p className="text-[11.5px] text-[var(--pg-dim)]">
                            {server.statusMessage}
                          </p>
                        ) : null}

                        {/* Inline instructions editor for built-in / seeded servers */}
                        {editingInstructionsId === server.id ? (
                          <div className="space-y-2 rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-surface)] p-2.5">
                            <label
                              htmlFor={`instr-${server.id}`}
                              className="block text-[11.5px] font-medium text-foreground"
                            >
                              Optional agent instructions (appended to system
                              prompt when active)
                            </label>
                            <textarea
                              id={`instr-${server.id}`}
                              rows={2}
                              value={instructionsDraft}
                              onChange={(e) =>
                                setInstructionsDraft(e.target.value)
                              }
                              placeholder="e.g., Prefer summary tools before listing all items."
                              className="w-full rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-bg)] p-2 text-[12px] text-foreground outline-none focus:border-[var(--wb-violet-ring)] focus:shadow-[0_0_0_2px_var(--wb-violet-wash)]"
                            />
                            <div className="flex justify-end gap-1.5">
                              <button
                                type="button"
                                onClick={() => setEditingInstructionsId(null)}
                                className={cn(
                                  "h-7 rounded-[6px] border border-[var(--pg-line)] px-2.5 text-[11.5px] text-[var(--pg-dim)] hover:text-foreground",
                                  focusRing,
                                )}
                              >
                                Cancel
                              </button>
                              <button
                                type="button"
                                disabled={isBusy}
                                onClick={async () => {
                                  await handlePatchServer(server, {
                                    instructions: instructionsDraft,
                                  });
                                  setEditingInstructionsId(null);
                                }}
                                className={cn(
                                  "h-7 rounded-[6px] bg-primary px-2.5 text-[11.5px] font-medium text-primary-foreground hover:opacity-90",
                                  focusRing,
                                )}
                              >
                                Save instructions
                              </button>
                            </div>
                          </div>
                        ) : server.instructions ? (
                          <p className="rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 py-1.5 text-[11.5px] text-[var(--pg-dim)]">
                            <span className="font-medium text-foreground">
                              Instructions:{" "}
                            </span>
                            {server.instructions}
                          </p>
                        ) : null}
                      </div>

                      {/* Expandable tools drawer */}
                      {(() => {
                        const mcpAppToolCount = server.tools.filter((t) =>
                          Boolean(t.uiResourceUri),
                        ).length;
                        return (
                      <div className="border-t border-[var(--pg-line)]">
                        <button
                          type="button"
                          aria-expanded={toolsOpen}
                          onClick={() =>
                            setExpandedTools((prev) => ({
                              ...prev,
                              [server.id]: !prev[server.id],
                            }))
                          }
                          className={cn(
                            "flex w-full items-center justify-between gap-2 px-3.5 py-2 max-[899px]:min-h-11 text-left text-[12px] text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-foreground",
                            focusRing,
                          )}
                        >
                          <span className="inline-flex items-center gap-1.5 font-medium">
                            {toolsOpen ? (
                              <ChevronDown className="size-3.5" aria-hidden />
                            ) : (
                              <ChevronRight className="size-3.5" aria-hidden />
                            )}
                            <Wrench className="size-3" aria-hidden />
                            Tools
                            <span className="font-mono text-[11px] tabular-nums">
                              ({server.enabledToolCount}/{server.totalToolCount})
                            </span>
                            {mcpAppToolCount > 0 ? (
                              <span className="rounded-[4px] border border-[var(--wb-blue-line)] bg-[var(--wb-blue-wash)] px-1.5 py-0 font-mono text-[11px] text-[var(--wb-blue)]">
                                {mcpAppToolCount}{" "}
                                {mcpAppToolCount === 1 ? "MCP App" : "MCP Apps"}
                              </span>
                            ) : null}
                          </span>
                          {server.id === "glider" ? (
                            <span className="font-mono text-[10.5px] text-[var(--pg-faint)]">
                              strict read-only allowlist
                            </span>
                          ) : null}
                        </button>

                        {toolsOpen ? (
                          <div className="space-y-2 border-t border-[var(--pg-line)] bg-[var(--pg-surface)] px-3.5 py-2.5">
                            {server.tools.length === 0 ? (
                              envDisabled ? (
                                <div className="text-[12px] text-[var(--pg-dim)]">
                                  <p>
                                    Glider Roslyn MCP is disabled by{" "}
                                    <code className="font-mono text-foreground">
                                      CODE_ANALYZER_ENABLED=false
                                    </code>
                                    . Restart the host with{" "}
                                    <code className="font-mono text-foreground">
                                      CODE_ANALYZER_ENABLED=true
                                    </code>{" "}
                                    to discover tools.
                                  </p>
                                  <EnvDisabledFlagButton />
                                </div>
                              ) : (
                                <p className="text-[12px] text-[var(--pg-faint)]">
                                  {server.enabled
                                    ? "No tools discovered yet. Click Reconnect to query the server."
                                    : "Enable this server to discover and select tools."}
                                </p>
                              )
                            ) : (
                              <>
                                <div className="flex flex-wrap items-center justify-between gap-2">
                                  {server.tools.length > 6 ? (
                                    <input
                                      type="search"
                                      value={toolSearch[server.id] ?? ""}
                                      onChange={(e) =>
                                        setToolSearch((prev) => ({
                                          ...prev,
                                          [server.id]: e.target.value,
                                        }))
                                      }
                                      placeholder="Filter tools..."
                                      className={cn(inputCls, "h-7 max-w-[240px]")}
                                    />
                                  ) : (
                                    <span className="text-[11px] text-[var(--pg-faint)]">
                                      Unchecked tools are hidden from the agent.
                                    </span>
                                  )}
                                  <div className="flex items-center gap-2 text-[11.5px]">
                                    <button
                                      type="button"
                                      disabled={isBusy}
                                      onClick={() =>
                                        void handleSetAllTools(server, true)
                                      }
                                      className={cn(
                                        "rounded-[4px] px-1 text-[var(--pg-dim)] underline-offset-2 hover:text-foreground hover:underline",
                                        focusRing,
                                      )}
                                    >
                                      Enable all
                                    </button>
                                    <span className="text-[var(--pg-faint)]">
                                      ·
                                    </span>
                                    <button
                                      type="button"
                                      disabled={isBusy}
                                      onClick={() =>
                                        void handleSetAllTools(server, false)
                                      }
                                      className={cn(
                                        "rounded-[4px] px-1 text-[var(--pg-dim)] underline-offset-2 hover:text-foreground hover:underline",
                                        focusRing,
                                      )}
                                    >
                                      Disable all
                                    </button>
                                  </div>
                                </div>

                                <ul className="wb-scroll max-h-64 space-y-1 overflow-y-auto pr-1">
                                  {visibleTools.map((tool) => (
                                    <li
                                      key={tool.name}
                                      className="flex items-start gap-2.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 py-1.5"
                                    >
                                      <input
                                        type="checkbox"
                                        checked={tool.enabled}
                                        disabled={isBusy}
                                        onChange={(e) =>
                                          void handleToggleTool(
                                            server,
                                            tool.name,
                                            e.target.checked,
                                          )
                                        }
                                        aria-label={`Toggle tool ${tool.name}`}
                                        className="mt-1 size-3.5 flex-none accent-[var(--wb-violet)]"
                                      />
                                      <div className="min-w-0 flex-1">
                                        <div className="flex flex-wrap items-center gap-1.5">
                                          <code className="font-mono text-[12px] font-medium text-foreground">
                                            {tool.name}
                                          </code>
                                          {tool.exposedName &&
                                          tool.exposedName !== tool.name ? (
                                            <span
                                              className="rounded-[4px] border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-1.5 py-0 font-mono text-[11px] text-[var(--wb-amber)]"
                                              title="Auto-prefixed because another enabled server exposes the same tool name"
                                            >
                                              as {tool.exposedName}
                                            </span>
                                          ) : null}
                                          <ToolBadges tool={tool} />
                                        </div>
                                        {tool.description ? (
                                          <p className="mt-0.5 line-clamp-2 text-[11.5px] leading-snug text-[var(--pg-dim)]">
                                            {tool.description}
                                          </p>
                                        ) : null}
                                      </div>
                                    </li>
                                  ))}
                                </ul>
                              </>
                            )}
                          </div>
                        ) : null}
                      </div>
                        );
                      })()}
                    </article>
                  );
                })
              )}
            </div>
          ) : view === "form" ? (
            <form onSubmit={handleSaveForm} className="space-y-4">
              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <div className="space-y-1">
                  <label
                    htmlFor="mcp-form-name"
                    className="block text-[12px] font-medium text-foreground"
                  >
                    Server name
                  </label>
                  <input
                    id="mcp-form-name"
                    type="text"
                    required
                    value={formName}
                    onChange={(e) => setFormName(e.target.value)}
                    placeholder="e.g. GitHub, Context7, Local Files"
                    className={inputCls}
                  />
                </div>

                <div className="space-y-1">
                  <label
                    htmlFor="mcp-form-scope"
                    className="block text-[12px] font-medium text-foreground"
                  >
                    Catalog scope
                  </label>
                  <select
                    id="mcp-form-scope"
                    value={formScope}
                    onChange={(e) =>
                      setFormScope(e.target.value as McpCatalogScope)
                    }
                    className={cn(selectCls, "w-full")}
                  >
                    {SCOPE_OPTIONS.map((opt) => (
                      <option key={opt.value} value={opt.value}>
                        {opt.label}
                      </option>
                    ))}
                  </select>
                </div>
              </div>

              {/* Transport selector */}
              <div className="space-y-1.5">
                <span className="block text-[12px] font-medium text-foreground">
                  Transport
                </span>
                <div className="grid grid-cols-2 gap-2">
                  <button
                    type="button"
                    disabled={registry?.allowStdio === false}
                    onClick={() => setFormTransport("stdio")}
                    className={cn(
                      "flex items-center gap-2 rounded-[8px] border px-3 py-2 text-left text-[12.5px] transition-colors disabled:cursor-not-allowed disabled:opacity-45",
                      formTransport === "stdio"
                        ? "border-[var(--wb-violet-line)] bg-[var(--wb-violet-wash)] text-foreground"
                        : "border-[var(--pg-line)] bg-[var(--pg-panel)] text-[var(--pg-dim)] hover:text-foreground",
                      focusRing,
                    )}
                  >
                    <Terminal className="size-4 flex-none" aria-hidden />
                    <span>
                      <span className="block font-medium">Local (stdio)</span>
                      <span className="block text-[11px] opacity-80">
                        Spawn npx, uvx, dotnet, or binary
                      </span>
                    </span>
                  </button>
                  <button
                    type="button"
                    onClick={() => setFormTransport("http")}
                    className={cn(
                      "flex items-center gap-2 rounded-[8px] border px-3 py-2 text-left text-[12.5px] transition-colors",
                      formTransport === "http"
                        ? "border-[var(--wb-violet-line)] bg-[var(--wb-violet-wash)] text-foreground"
                        : "border-[var(--pg-line)] bg-[var(--pg-panel)] text-[var(--pg-dim)] hover:text-foreground",
                      focusRing,
                    )}
                  >
                    <Globe className="size-4 flex-none" aria-hidden />
                    <span>
                      <span className="block font-medium">
                        Remote (HTTP / SSE)
                      </span>
                      <span className="block text-[11px] opacity-80">
                        Streamable HTTP or legacy SSE URL
                      </span>
                    </span>
                  </button>
                </div>
              </div>

              {formTransport === "stdio" ? (
                <div className="space-y-3 rounded-[10px] border border-[var(--pg-line)] bg-[var(--pg-panel)] p-3.5">
                  <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                    <div className="space-y-1">
                      <label
                        htmlFor="mcp-form-cmd"
                        className="block text-[12px] font-medium text-foreground"
                      >
                        Command
                      </label>
                      <input
                        id="mcp-form-cmd"
                        type="text"
                        required
                        value={formCommand}
                        onChange={(e) => setFormCommand(e.target.value)}
                        placeholder="npx, uvx, dotnet, node..."
                        className={cn(inputCls, "font-mono")}
                      />
                    </div>
                    <div className="space-y-1">
                      <label
                        htmlFor="mcp-form-cwd"
                        className="block text-[12px] font-medium text-foreground"
                      >
                        Working directory{" "}
                        <span className="font-normal text-[var(--pg-faint)]">
                          (optional)
                        </span>
                      </label>
                      <input
                        id="mcp-form-cwd"
                        type="text"
                        value={formWorkingDir}
                        onChange={(e) => setFormWorkingDir(e.target.value)}
                        placeholder="Defaults to playground process folder"
                        className={cn(inputCls, "font-mono")}
                      />
                    </div>
                  </div>

                  {/* Args list */}
                  <div className="space-y-1.5">
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-[12px] font-medium text-foreground">
                        Arguments
                      </span>
                      <button
                        type="button"
                        onClick={() => setFormArgs([...formArgs, ""])}
                        className={cn(
                          "inline-flex items-center gap-1 rounded-[6px] border border-[var(--pg-line)] px-2 py-0.5 text-[11.5px] font-medium text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground",
                          focusRing,
                        )}
                      >
                        <Plus className="size-3" aria-hidden />
                        Add argument
                      </button>
                    </div>
                    {formArgs.length === 0 ? (
                      <p className="text-[11.5px] text-[var(--pg-faint)]">
                        No arguments configured. Click &ldquo;Add
                        argument&rdquo; for flags or package names (e.g.{" "}
                        <code className="font-mono">-y</code>,{" "}
                        <code className="font-mono">
                          @modelcontextprotocol/server-everything
                        </code>
                        ).
                      </p>
                    ) : (
                      <div className="space-y-1.5">
                        {formArgs.map((arg, idx) => (
                          <div key={idx} className="flex items-center gap-1.5">
                            <input
                              type="text"
                              value={arg}
                              onChange={(e) => {
                                const next = [...formArgs];
                                next[idx] = e.target.value;
                                setFormArgs(next);
                              }}
                              placeholder={`Argument #${idx + 1}`}
                              aria-label={`Argument ${idx + 1}`}
                              className={cn(inputCls, "font-mono text-[12px]")}
                            />
                            <button
                              type="button"
                              onClick={() =>
                                setFormArgs(formArgs.filter((_, i) => i !== idx))
                              }
                              aria-label={`Remove argument ${idx + 1}`}
                              className={cn(
                                "inline-flex size-8 flex-none items-center justify-center rounded-[6px] text-[var(--pg-dim)] hover:bg-[var(--pg-raised)] hover:text-[var(--wb-red)]",
                                focusRing,
                              )}
                            >
                              <Trash2 className="size-3.5" aria-hidden />
                            </button>
                          </div>
                        ))}
                      </div>
                    )}
                  </div>

                  <KeyValueEditor
                    label="Environment variables"
                    keyPlaceholder="API_KEY"
                    valuePlaceholder="${MY_API_KEY} or literal value"
                    rows={formEnv}
                    onChange={setFormEnv}
                    hint="Supports ${ENV_VAR} expansion from the backend environment. Sensitive keys are automatically masked."
                  />
                </div>
              ) : (
                <div className="space-y-3 rounded-[10px] border border-[var(--pg-line)] bg-[var(--pg-panel)] p-3.5">
                  <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
                    <div className="space-y-1 sm:col-span-2">
                      <label
                        htmlFor="mcp-form-url"
                        className="block text-[12px] font-medium text-foreground"
                      >
                        Server URL
                      </label>
                      <input
                        id="mcp-form-url"
                        type="url"
                        required
                        value={formUrl}
                        onChange={(e) => setFormUrl(e.target.value)}
                        placeholder="https://example.com/mcp or http://localhost:3001/sse"
                        className={cn(inputCls, "font-mono")}
                      />
                    </div>
                    <div className="space-y-1">
                      <label
                        htmlFor="mcp-form-httpmode"
                        className="block text-[12px] font-medium text-foreground"
                      >
                        HTTP mode
                      </label>
                      <select
                        id="mcp-form-httpmode"
                        value={formHttpMode}
                        onChange={(e) =>
                          setFormHttpMode(e.target.value as McpHttpMode)
                        }
                        className={cn(selectCls, "w-full")}
                      >
                        {HTTP_MODE_OPTIONS.map((opt) => (
                          <option key={opt.value} value={opt.value}>
                            {opt.label}
                          </option>
                        ))}
                      </select>
                    </div>
                  </div>

                  <KeyValueEditor
                    label="HTTP headers"
                    keyPlaceholder="Authorization"
                    valuePlaceholder="Bearer ${API_TOKEN}"
                    rows={formHeaders}
                    onChange={setFormHeaders}
                    hint="Use headers for Bearer tokens or API keys. Supports ${ENV_VAR} expansion from the backend environment."
                  />
                </div>
              )}

              {/* Optional per-server agent instructions */}
              <div className="space-y-1">
                <label
                  htmlFor="mcp-form-instructions"
                  className="block text-[12px] font-medium text-foreground"
                >
                  Agent instructions{" "}
                  <span className="font-normal text-[var(--pg-faint)]">
                    (optional)
                  </span>
                </label>
                <textarea
                  id="mcp-form-instructions"
                  rows={2}
                  value={formInstructions}
                  onChange={(e) => setFormInstructions(e.target.value)}
                  placeholder="Optional usage guidance injected into the system prompt whenever this server's tools are active."
                  className="w-full rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] p-2.5 text-[12.5px] text-foreground outline-none placeholder:text-[var(--pg-faint)] focus:border-[var(--wb-violet-ring)] focus:shadow-[0_0_0_2px_var(--wb-violet-wash)]"
                />
              </div>

              <label className="inline-flex cursor-pointer items-center gap-2 text-[12.5px] text-foreground">
                <input
                  type="checkbox"
                  checked={formEnabled}
                  onChange={(e) => setFormEnabled(e.target.checked)}
                  className="size-3.5 accent-[var(--wb-violet)]"
                />
                Enable and connect immediately on save
              </label>

              {/* Inline Test Connection results */}
              {testResult ? (
                <div
                  className={cn(
                    "space-y-2 rounded-[8px] border p-3 text-[12px]",
                    testResult.ok
                      ? "border-[color-mix(in_srgb,var(--pg-fixed)_38%,transparent)] bg-[color-mix(in_srgb,var(--pg-fixed)_10%,transparent)]"
                      : "border-[var(--wb-red-line)] bg-[var(--wb-red-wash)]",
                  )}
                >
                  <div className="flex items-center justify-between gap-2 font-medium">
                    <span
                      className={
                        testResult.ok
                          ? "text-[var(--pg-fixed)]"
                          : "text-[var(--wb-red)]"
                      }
                    >
                      {testResult.ok ? (
                        <span className="inline-flex items-center gap-1.5">
                          <Check className="size-3.5" aria-hidden />
                          Connected · discovered {testResult.tools.length}{" "}
                          {testResult.tools.length === 1 ? "tool" : "tools"}
                        </span>
                      ) : (
                        testResult.error || "Connection failed."
                      )}
                    </span>
                    <span className="font-mono text-[11px] text-[var(--pg-dim)] tabular-nums">
                      {testResult.durationMs} ms
                    </span>
                  </div>
                  {testResult.warnings.length > 0 ? (
                    <ul className="list-disc space-y-0.5 pl-4 text-[11.5px] text-[var(--wb-amber)]">
                      {testResult.warnings.map((w, i) => (
                        <li key={i}>{w}</li>
                      ))}
                    </ul>
                  ) : null}
                  {testResult.tools.length > 0 ? (
                    <div className="flex flex-wrap gap-1 pt-0.5">
                      {testResult.tools.slice(0, 16).map((t) => (
                        <span
                          key={t.name}
                          className="rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-bg)] px-1.5 py-0.5 font-mono text-[11px] text-foreground"
                        >
                          {t.name}
                        </span>
                      ))}
                      {testResult.tools.length > 16 ? (
                        <span className="px-1 py-0.5 font-mono text-[11px] text-[var(--pg-dim)]">
                          +{testResult.tools.length - 16} more
                        </span>
                      ) : null}
                    </div>
                  ) : null}
                </div>
              ) : null}

              {/* Form actions */}
              <div className="flex flex-wrap items-center justify-between gap-2 border-t border-[var(--pg-line)] pt-3">
                <button
                  type="button"
                  disabled={formTesting || formSaving}
                  onClick={() => void handleTestConnection()}
                  data-mcp-test-btn
                  className={cn(
                    "inline-flex h-8 items-center gap-1.5 rounded-[6px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-3 text-[12.5px] font-medium text-foreground transition-colors hover:bg-[var(--pg-raised)] disabled:opacity-50",
                    focusRing,
                  )}
                >
                  {formTesting ? (
                    <Loader2 className="size-3.5 animate-spin" aria-hidden />
                  ) : (
                    <Zap className="size-3.5 text-[var(--wb-amber)]" aria-hidden />
                  )}
                  Test connection
                </button>

                <div className="flex items-center gap-2">
                  <button
                    type="button"
                    onClick={() => {
                      setView("list");
                      setBannerError(null);
                    }}
                    className={cn(
                      "inline-flex h-8 items-center rounded-[6px] border border-[var(--pg-line)] px-3 text-[12.5px] font-medium text-[var(--pg-dim)] hover:text-foreground",
                      focusRing,
                    )}
                  >
                    Cancel
                  </button>
                  <button
                    type="submit"
                    disabled={formSaving}
                    data-mcp-save-btn
                    className={cn(
                      "inline-flex h-8 items-center gap-1.5 rounded-[6px] bg-primary px-3.5 text-[12.5px] font-medium text-primary-foreground transition-opacity hover:opacity-90 disabled:opacity-50",
                      focusRing,
                    )}
                  >
                    {formSaving ? (
                      <Loader2 className="size-3.5 animate-spin" aria-hidden />
                    ) : null}
                    {editingServer ? "Save changes" : "Add server"}
                  </button>
                </div>
              </div>
            </form>
          ) : (
            /* Import JSON view */
            <div className="space-y-4">
              <div className="space-y-1.5">
                <label
                  htmlFor="mcp-import-json"
                  className="block text-[12px] font-medium text-foreground"
                >
                  MCP configuration JSON
                </label>
                <textarea
                  id="mcp-import-json"
                  rows={10}
                  value={importText}
                  onChange={(e) => {
                    setImportText(e.target.value);
                    setImportResult(null);
                  }}
                  placeholder={IMPORT_PLACEHOLDER}
                  className="wb-scroll w-full rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-surface)] p-3 font-mono text-[12px] leading-relaxed text-foreground outline-none placeholder:text-[var(--pg-faint)] focus:border-[var(--wb-violet-ring)] focus:shadow-[0_0_0_2px_var(--wb-violet-wash)]"
                />
              </div>

              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <div className="space-y-1">
                  <label
                    htmlFor="mcp-import-scope"
                    className="block text-[12px] font-medium text-foreground"
                  >
                    Default catalog scope
                  </label>
                  <select
                    id="mcp-import-scope"
                    value={importScope}
                    onChange={(e) =>
                      setImportScope(e.target.value as McpCatalogScope)
                    }
                    className={cn(selectCls, "w-full")}
                  >
                    {SCOPE_OPTIONS.map((opt) => (
                      <option key={opt.value} value={opt.value}>
                        {opt.label}
                      </option>
                    ))}
                  </select>
                </div>

                <div className="space-y-1">
                  <label
                    htmlFor="mcp-import-conflict"
                    className="block text-[12px] font-medium text-foreground"
                  >
                    Duplicate server names
                  </label>
                  <select
                    id="mcp-import-conflict"
                    value={importConflict}
                    onChange={(e) =>
                      setImportConflict(
                        e.target.value as "skip" | "overwrite",
                      )
                    }
                    className={cn(selectCls, "w-full")}
                  >
                    <option value="skip">Skip existing servers</option>
                    <option value="overwrite">
                      Overwrite existing user servers
                    </option>
                  </select>
                </div>
              </div>

              {importResult ? (
                <div className="space-y-2 rounded-[8px] border border-[var(--pg-line)] bg-[var(--pg-panel)] p-3">
                  <div className="flex items-center justify-between gap-2 text-[12px]">
                    <span className="font-medium text-foreground">
                      Parsed servers ({importResult.items.length})
                    </span>
                  </div>
                  {importResult.warnings.length > 0 ? (
                    <ul className="list-disc space-y-0.5 pl-4 text-[11.5px] text-[var(--wb-amber)]">
                      {importResult.warnings.map((w, i) => (
                        <li key={i}>{w}</li>
                      ))}
                    </ul>
                  ) : null}
                  {importResult.items.length > 0 ? (
                    <ul className="space-y-1.5">
                      {importResult.items.map((item) => {
                        const effectiveAction =
                          item.exists && item.existingOrigin === "user"
                            ? importConflict === "overwrite"
                              ? "overwrite"
                              : "skip"
                            : item.action;
                        return (
                          <li
                            key={item.id}
                            className="flex flex-wrap items-center justify-between gap-2 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 py-1.5 text-[12px]"
                          >
                            <div className="min-w-0 flex-1">
                              <span className="font-medium text-foreground">
                                {item.name}
                              </span>{" "}
                              <span className="font-mono text-[11px] text-[var(--pg-faint)]">
                                ({item.transport})
                              </span>
                              <p className="truncate font-mono text-[11px] text-[var(--pg-dim)]">
                                {item.summary}
                              </p>
                            </div>
                            <span
                              className={cn(
                                "rounded-[4px] border px-1.5 py-0 font-mono text-[10.5px]",
                                effectiveAction === "create"
                                  ? "border-[color-mix(in_srgb,var(--pg-fixed)_38%,transparent)] bg-[color-mix(in_srgb,var(--pg-fixed)_10%,transparent)] text-[var(--pg-fixed)]"
                                  : effectiveAction === "overwrite"
                                    ? "border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] text-[var(--wb-amber)]"
                                    : effectiveAction === "blocked"
                                      ? "border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] text-[var(--wb-red)]"
                                      : "border-[var(--pg-line)] text-[var(--pg-dim)]",
                              )}
                            >
                              {effectiveAction}
                            </span>
                          </li>
                        );
                      })}
                    </ul>
                  ) : null}
                </div>
              ) : null}

              <div className="flex flex-wrap items-center justify-between gap-2 border-t border-[var(--pg-line)] pt-3">
                <button
                  type="button"
                  disabled={importBusy || !importText.trim()}
                  onClick={() => void handleImportPreview()}
                  className={cn(
                    "inline-flex h-8 items-center gap-1.5 rounded-[6px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-3 text-[12.5px] font-medium text-foreground transition-colors hover:bg-[var(--pg-raised)] disabled:opacity-50",
                    focusRing,
                  )}
                >
                  {importBusy ? (
                    <Loader2 className="size-3.5 animate-spin" aria-hidden />
                  ) : null}
                  Preview
                </button>

                <div className="flex items-center gap-2">
                  <button
                    type="button"
                    onClick={() => {
                      setView("list");
                      setBannerError(null);
                    }}
                    className={cn(
                      "inline-flex h-8 items-center rounded-[6px] border border-[var(--pg-line)] px-3 text-[12.5px] font-medium text-[var(--pg-dim)] hover:text-foreground",
                      focusRing,
                    )}
                  >
                    Cancel
                  </button>
                  <button
                    type="button"
                    disabled={importBusy || !importText.trim()}
                    onClick={() => void handleImportCommit()}
                    data-mcp-import-commit
                    className={cn(
                      "inline-flex h-8 items-center gap-1.5 rounded-[6px] bg-primary px-3.5 text-[12.5px] font-medium text-primary-foreground transition-opacity hover:opacity-90 disabled:opacity-50",
                      focusRing,
                    )}
                  >
                    {importBusy ? (
                      <Loader2 className="size-3.5 animate-spin" aria-hidden />
                    ) : null}
                    Import servers
                  </button>
                </div>
              </div>
            </div>
          )}
        </div>

        {/* Footer */}
        {registry ? (
          <footer className="flex flex-none flex-wrap items-center justify-between gap-2 border-t border-[var(--pg-line)] bg-[var(--pg-surface)] px-5 py-2 font-mono text-[11px] text-[var(--pg-faint)]">
            <span
              className="min-w-0 truncate"
              title={formatConfigPath(registry.configPath)}
            >
              Config: {formatConfigPath(registry.configPath)}
            </span>
            <span className="flex-none tabular-nums">
              Timeouts: {registry.connectTimeoutSeconds}s connect ·{" "}
              {registry.toolTimeoutSeconds}s tool
            </span>
          </footer>
        ) : null}
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  );
}
