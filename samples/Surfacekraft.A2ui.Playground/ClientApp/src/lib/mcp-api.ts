"use client";

export type McpServerOrigin = "builtIn" | "seeded" | "user";
export type McpTransportKind = "stdio" | "http";
export type McpHttpMode = "auto" | "streamableHttp" | "sse";
export type McpCatalogScope = "all" | "playground" | "code-analyzer";
export type McpServerStatus =
  | "disabled"
  | "connecting"
  | "ready"
  | "error"
  | "disconnected";

export const MCP_MASK_VALUE = "••••";

export type McpMaskedEntry = {
  key: string;
  value: string;
  isSecret: boolean;
  hasValue: boolean;
};

export type McpToolInfo = {
  name: string;
  exposedName?: string | null;
  title?: string | null;
  description?: string | null;
  enabled: boolean;
  readOnlyHint?: boolean | null;
  destructiveHint?: boolean | null;
  idempotentHint?: boolean | null;
  openWorldHint?: boolean | null;
  isDryRunPreview?: boolean;
  uiResourceUri?: string | null;
};

export type McpServerSnapshot = {
  id: string;
  name: string;
  origin: McpServerOrigin;
  transport: McpTransportKind;
  httpMode: McpHttpMode;
  enabled: boolean;
  catalogScope: McpCatalogScope;
  status: McpServerStatus;
  statusMessage?: string | null;
  command?: string | null;
  args: string[];
  workingDirectory?: string | null;
  env: McpMaskedEntry[];
  url?: string | null;
  headers: McpMaskedEntry[];
  instructions?: string | null;
  tools: McpToolInfo[];
  enabledToolCount: number;
  totalToolCount: number;
  lastConnectedAt?: string | null;
  workspaceSummary?: string | null;
};

export type McpRegistrySnapshot = {
  allowStdio: boolean;
  connectTimeoutSeconds: number;
  toolTimeoutSeconds: number;
  configPath: string;
  servers: McpServerSnapshot[];
};

export type McpKeyValueInput = {
  key: string;
  value?: string | null;
  isSecret?: boolean | null;
  keepExisting?: boolean;
};

export type McpServerUpsertRequest = {
  id?: string | null;
  name: string;
  transport: McpTransportKind;
  httpMode?: McpHttpMode;
  enabled?: boolean;
  catalogScope: McpCatalogScope;
  command?: string | null;
  args?: string[];
  workingDirectory?: string | null;
  env?: McpKeyValueInput[];
  url?: string | null;
  headers?: McpKeyValueInput[];
  instructions?: string | null;
  disabledTools?: string[];
};

export type McpServerPatchRequest = {
  enabled?: boolean;
  catalogScope?: McpCatalogScope;
  disabledTools?: string[];
  instructions?: string | null;
};

export type McpMutationResponse = {
  ok: boolean;
  error?: string;
  server?: McpServerSnapshot;
  registry?: McpRegistrySnapshot;
};

export type McpTestConnectionResult = {
  ok: boolean;
  error?: string | null;
  durationMs: number;
  tools: McpToolInfo[];
  warnings: string[];
};

export type McpImportPreviewItem = {
  id: string;
  name: string;
  transport: McpTransportKind;
  httpMode: McpHttpMode;
  summary: string;
  exists: boolean;
  existingOrigin?: McpServerOrigin | null;
  action: "create" | "overwrite" | "skip" | "blocked";
};

export type McpImportJsonResult = {
  ok: boolean;
  previewOnly: boolean;
  importedCount: number;
  overwrittenCount: number;
  skippedCount: number;
  error?: string | null;
  warnings: string[];
  items: McpImportPreviewItem[];
  registry?: McpRegistrySnapshot | null;
};

async function parseError(res: Response): Promise<string> {
  try {
    const body = (await res.json()) as { error?: string };
    if (typeof body?.error === "string" && body.error.trim()) {
      return body.error;
    }
  } catch {
    // Ignore JSON parse errors on non-JSON failure responses.
  }
  return `Request failed (HTTP ${res.status}).`;
}

export async function fetchMcpRegistry(
  signal?: AbortSignal,
): Promise<McpRegistrySnapshot> {
  const res = await fetch("/api/mcp/servers", {
    cache: "no-store",
    signal,
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as McpRegistrySnapshot;
}

export async function addMcpServer(
  req: McpServerUpsertRequest,
): Promise<McpMutationResponse> {
  const res = await fetch("/api/mcp/servers", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as McpMutationResponse;
}

export async function updateMcpServer(
  id: string,
  req: McpServerUpsertRequest,
): Promise<McpMutationResponse> {
  const res = await fetch(`/api/mcp/servers/${encodeURIComponent(id)}`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as McpMutationResponse;
}

export async function patchMcpServer(
  id: string,
  req: McpServerPatchRequest,
): Promise<McpMutationResponse> {
  const res = await fetch(`/api/mcp/servers/${encodeURIComponent(id)}`, {
    method: "PATCH",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as McpMutationResponse;
}

export async function deleteMcpServer(id: string): Promise<McpMutationResponse> {
  const res = await fetch(`/api/mcp/servers/${encodeURIComponent(id)}`, {
    method: "DELETE",
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as McpMutationResponse;
}

export async function reconnectMcpServer(
  id: string,
): Promise<McpMutationResponse> {
  const res = await fetch(
    `/api/mcp/servers/${encodeURIComponent(id)}/reconnect`,
    { method: "POST" },
  );
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as McpMutationResponse;
}

export async function testMcpConnection(
  req: McpServerUpsertRequest,
  existingServerId?: string | null,
): Promise<McpTestConnectionResult> {
  const url = existingServerId
    ? `/api/mcp/servers/${encodeURIComponent(existingServerId)}/test`
    : "/api/mcp/servers/test";
  const res = await fetch(url, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as McpTestConnectionResult;
}

export async function importMcpJson(req: {
  json: string;
  conflictMode: "preview" | "skip" | "overwrite";
  defaultCatalogScope: McpCatalogScope;
}): Promise<McpImportJsonResult> {
  const res = await fetch("/api/mcp/servers/import", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as McpImportJsonResult;
}

export function serverAppliesToCatalog(
  scope: McpCatalogScope,
  catalogId: string,
): boolean {
  if (scope === "all") return true;
  if (scope === "code-analyzer") return catalogId === "code-analyzer";
  return catalogId !== "code-analyzer";
}
