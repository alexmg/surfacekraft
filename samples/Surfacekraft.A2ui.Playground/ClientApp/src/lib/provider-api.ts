"use client";

import type { ModelProviderOrigin, OpenAiApiMode } from "./model-options";

export const PROVIDER_MASK_VALUE = "••••";

export type ModelProviderSnapshot = {
  id: string;
  label: string;
  origin: ModelProviderOrigin;
  endpoint?: string | null;
  endpointDisplay?: string | null;
  model?: string | null;
  apiKey?: string | null;
  hasApiKey: boolean;
  apiMode: OpenAiApiMode;
  note?: string | null;
  enabled: boolean;
  isDefault: boolean;
  available: boolean;
  unavailableReason?: string | null;
};

export type ModelProviderRegistrySnapshot = {
  configPath: string;
  defaultProviderId?: string | null;
  providers: ModelProviderSnapshot[];
};

export type ModelProviderUpsertRequest = {
  id?: string | null;
  label: string;
  endpoint: string;
  model: string;
  apiKey?: string | null;
  keepExistingApiKey?: boolean;
  apiMode?: OpenAiApiMode;
  note?: string | null;
  enabled?: boolean;
  isDefault?: boolean;
};

export type ModelProviderPatchRequest = {
  enabled?: boolean;
  apiMode?: OpenAiApiMode;
  isDefault?: boolean;
};

export type ModelProviderMutationResponse = {
  ok: boolean;
  error?: string;
  provider?: ModelProviderSnapshot;
  registry?: ModelProviderRegistrySnapshot;
};

export type ModelProviderTestResult = {
  ok: boolean;
  error?: string | null;
  durationMs: number;
  model?: string | null;
  apiMode: OpenAiApiMode;
  endpointDisplay?: string | null;
  replyPreview?: string | null;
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

export async function fetchProviderRegistry(
  signal?: AbortSignal,
): Promise<ModelProviderRegistrySnapshot> {
  const res = await fetch("/api/providers", {
    cache: "no-store",
    signal,
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as ModelProviderRegistrySnapshot;
}

export async function addProvider(
  req: ModelProviderUpsertRequest,
): Promise<ModelProviderMutationResponse> {
  const res = await fetch("/api/providers", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as ModelProviderMutationResponse;
}

export async function updateProvider(
  id: string,
  req: ModelProviderUpsertRequest,
): Promise<ModelProviderMutationResponse> {
  const res = await fetch(`/api/providers/${encodeURIComponent(id)}`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as ModelProviderMutationResponse;
}

export async function patchProvider(
  id: string,
  req: ModelProviderPatchRequest,
): Promise<ModelProviderMutationResponse> {
  const res = await fetch(`/api/providers/${encodeURIComponent(id)}`, {
    method: "PATCH",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as ModelProviderMutationResponse;
}

export async function deleteProvider(
  id: string,
): Promise<ModelProviderMutationResponse> {
  const res = await fetch(`/api/providers/${encodeURIComponent(id)}`, {
    method: "DELETE",
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as ModelProviderMutationResponse;
}

export async function setDefaultProvider(
  id: string,
): Promise<ModelProviderMutationResponse> {
  const res = await fetch(`/api/providers/${encodeURIComponent(id)}/default`, {
    method: "POST",
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as ModelProviderMutationResponse;
}

export async function testProviderConnection(
  req?: ModelProviderUpsertRequest | null,
  existingProviderId?: string | null,
): Promise<ModelProviderTestResult> {
  const url = existingProviderId
    ? `/api/providers/${encodeURIComponent(existingProviderId)}/test`
    : "/api/providers/test";
  const res = await fetch(url, {
    method: "POST",
    headers: req ? { "Content-Type": "application/json" } : undefined,
    body: req ? JSON.stringify(req) : undefined,
  });
  if (!res.ok) throw new Error(await parseError(res));
  return (await res.json()) as ModelProviderTestResult;
}
