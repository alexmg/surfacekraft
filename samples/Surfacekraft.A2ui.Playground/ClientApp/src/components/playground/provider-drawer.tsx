"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Dialog as DialogPrimitive } from "radix-ui";
import {
  AlertTriangle,
  ArrowLeft,
  Check,
  Cpu,
  Eye,
  EyeOff,
  Loader2,
  Pencil,
  Plus,
  RefreshCw,
  Star,
  Trash2,
  X,
  Zap,
} from "lucide-react";
import { formatConfigPath } from "@/lib/format-config-path";
import type { OpenAiApiMode } from "@/lib/model-options";
import {
  addProvider,
  deleteProvider,
  patchProvider,
  PROVIDER_MASK_VALUE,
  setDefaultProvider,
  testProviderConnection,
  updateProvider,
} from "@/lib/provider-api";
import type {
  ModelProviderRegistrySnapshot,
  ModelProviderSnapshot,
  ModelProviderTestResult,
  ModelProviderUpsertRequest,
} from "@/lib/provider-api";
import { cn } from "@/lib/utils";
import { focusRing } from "./composer";

type DrawerView = "list" | "form";

const inputCls =
  "h-8 w-full rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 text-[12.5px] text-foreground outline-none placeholder:text-[var(--pg-faint)] focus:border-[var(--wb-violet-ring)] focus:shadow-[0_0_0_2px_var(--wb-violet-wash)]";

const selectCls =
  "h-8 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2 text-[12px] text-foreground outline-none focus:border-[var(--wb-violet-ring)] focus:shadow-[0_0_0_2px_var(--wb-violet-wash)]";

const PROVIDER_PRESETS: Array<{
  name: string;
  label: string;
  endpoint: string;
  model: string;
  apiKey: string;
  apiMode: OpenAiApiMode;
  note: string;
}> = [
  {
    name: "OpenAI",
    label: "OpenAI GPT-4o",
    endpoint: "https://api.openai.com/v1",
    model: "gpt-4o",
    apiKey: "${OPENAI_API_KEY}",
    apiMode: "chat",
    note: "api.openai.com",
  },
  {
    name: "OpenAI Responses",
    label: "OpenAI GPT-5 (Responses)",
    endpoint: "https://api.openai.com/v1",
    model: "gpt-5",
    apiKey: "${OPENAI_API_KEY}",
    apiMode: "responses",
    note: "Responses API",
  },
  {
    name: "Azure Foundry",
    label: "Azure Foundry (Responses)",
    endpoint: "https://<resource>.services.ai.azure.com/openai/v1",
    model: "gpt-5",
    apiKey: "${AZURE_OPENAI_API_KEY}",
    apiMode: "responses",
    note: "Azure AI Foundry",
  },
  {
    name: "Ollama (local)",
    label: "Ollama Local",
    endpoint: "http://localhost:11434/v1",
    model: "qwen3:14b",
    apiKey: "",
    apiMode: "chat",
    note: "localhost:11434",
  },
  {
    name: "OpenRouter",
    label: "OpenRouter",
    endpoint: "https://openrouter.ai/api/v1",
    model: "openai/gpt-4o",
    apiKey: "${OPENROUTER_API_KEY}",
    apiMode: "chat",
    note: "openrouter.ai",
  },
];

function statusStyle(provider: ModelProviderSnapshot): {
  dot: string;
  badge: string;
  label: string;
} {
  if (!provider.enabled) {
    return {
      dot: "bg-[var(--pg-faint)]",
      badge:
        "border-[var(--pg-line)] bg-[var(--pg-surface)] text-[var(--pg-faint)]",
      label: "disabled",
    };
  }
  if (provider.available) {
    return {
      dot: "bg-[var(--pg-fixed)]",
      badge:
        "border-[color-mix(in_srgb,var(--pg-fixed)_38%,transparent)] bg-[color-mix(in_srgb,var(--pg-fixed)_10%,transparent)] text-[var(--pg-fixed)]",
      label: "ready",
    };
  }
  return {
    dot: "bg-[var(--wb-red)]",
    badge:
      "border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] text-[var(--wb-red)]",
    label: "unavailable",
  };
}

function originLabel(origin: ModelProviderSnapshot["origin"]): string {
  switch (origin) {
    case "env":
      return "env";
    case "seeded":
      return "seeded";
    default:
      return "custom";
  }
}

/**
 * Modal drawer for inspecting and managing Playground model providers:
 * - Legacy OPENAI_* env provider, appsettings-seeded profiles, and user-added providers
 * - Toggle enablement, Chat vs Responses API mode, set default/active model, test connectivity
 * - Add/Edit custom OpenAI-compatible endpoints with masked keys and ${ENV_VAR} support
 */
export function ProviderDrawer({
  open,
  onOpenChange,
  registry,
  activeModelId,
  onSelectModel,
  onRegistryChange,
  onRefreshRegistry,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  registry: ModelProviderRegistrySnapshot | null;
  activeModelId: string;
  onSelectModel: (id: string) => void;
  onRegistryChange: (next: ModelProviderRegistrySnapshot) => void;
  onRefreshRegistry: () => Promise<void>;
}) {
  const [view, setView] = useState<DrawerView>("list");
  const [busyId, setBusyId] = useState<string | null>(null);
  const [refreshing, setRefreshing] = useState(false);
  const [bannerError, setBannerError] = useState<string | null>(null);
  const [confirmDeleteId, setConfirmDeleteId] = useState<string | null>(null);
  const [cardTestResults, setCardTestResults] = useState<
    Record<string, ModelProviderTestResult>
  >({});

  // Add / Edit form state
  const [editingProvider, setEditingProvider] =
    useState<ModelProviderSnapshot | null>(null);
  const [formLabel, setFormLabel] = useState("");
  const [formEndpoint, setFormEndpoint] = useState("");
  const [formModel, setFormModel] = useState("");
  const [formApiKey, setFormApiKey] = useState("");
  const [formKeepExistingKey, setFormKeepExistingKey] = useState(false);
  const [formRevealKey, setFormRevealKey] = useState(false);
  const [formApiMode, setFormApiMode] = useState<OpenAiApiMode>("chat");
  const [formNote, setFormNote] = useState("");
  const [formEnabled, setFormEnabled] = useState(true);
  const [formIsDefault, setFormIsDefault] = useState(false);
  const [formSaving, setFormSaving] = useState(false);
  const [formTesting, setFormTesting] = useState(false);
  const [testResult, setTestResult] = useState<ModelProviderTestResult | null>(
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
        err instanceof Error ? err.message : "Failed to refresh model providers.",
      );
    } finally {
      setRefreshing(false);
    }
  }, [onRefreshRegistry]);

  const openAddForm = () => {
    setEditingProvider(null);
    setFormLabel("");
    setFormEndpoint("https://api.openai.com/v1");
    setFormModel("gpt-4o");
    setFormApiKey("");
    setFormKeepExistingKey(false);
    setFormRevealKey(false);
    setFormApiMode("chat");
    setFormNote("");
    setFormEnabled(true);
    setFormIsDefault(false);
    setTestResult(null);
    setBannerError(null);
    setView("form");
  };

  const openEditForm = (provider: ModelProviderSnapshot) => {
    setEditingProvider(provider);
    setFormLabel(provider.label);
    setFormEndpoint(provider.endpoint ?? "");
    setFormModel(provider.model ?? "");
    setFormApiKey("");
    setFormKeepExistingKey(provider.hasApiKey);
    setFormRevealKey(false);
    setFormApiMode(provider.apiMode);
    setFormNote(provider.note ?? "");
    setFormEnabled(provider.enabled);
    setFormIsDefault(provider.isDefault);
    setTestResult(null);
    setBannerError(null);
    setView("form");
  };

  const applyPreset = (preset: (typeof PROVIDER_PRESETS)[number]) => {
    setFormLabel(preset.label);
    setFormEndpoint(preset.endpoint);
    setFormModel(preset.model);
    setFormApiKey(preset.apiKey);
    setFormKeepExistingKey(false);
    setFormApiMode(preset.apiMode);
    setFormNote(preset.note);
    setTestResult(null);
  };

  const buildFormPayload = (): ModelProviderUpsertRequest => ({
    label: formLabel.trim(),
    endpoint: formEndpoint.trim(),
    model: formModel.trim(),
    apiKey: formKeepExistingKey ? PROVIDER_MASK_VALUE : formApiKey.trim(),
    keepExistingApiKey: formKeepExistingKey,
    apiMode: formApiMode,
    note: formNote.trim() || null,
    enabled: formEnabled,
    isDefault: formIsDefault,
  });

  const handleTestFormConnection = async () => {
    setFormTesting(true);
    setTestResult(null);
    setBannerError(null);
    try {
      const result = await testProviderConnection(
        buildFormPayload(),
        editingProvider?.id,
      );
      setTestResult(result);
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Provider connection test failed.",
      );
    } finally {
      setFormTesting(false);
    }
  };

  const handleTestCardConnection = async (provider: ModelProviderSnapshot) => {
    setBusyId(provider.id);
    setBannerError(null);
    try {
      const result = await testProviderConnection(null, provider.id);
      setCardTestResults((prev) => ({ ...prev, [provider.id]: result }));
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Provider connection test failed.",
      );
    } finally {
      setBusyId(null);
    }
  };

  const handleSaveForm = async (e: React.FormEvent) => {
    e.preventDefault();
    setFormSaving(true);
    setBannerError(null);
    try {
      const payload = buildFormPayload();
      const res = editingProvider
        ? await updateProvider(editingProvider.id, payload)
        : await addProvider(payload);
      if (res.registry) onRegistryChange(res.registry);
      else await onRefreshRegistry();
      if (res.provider?.available && (!activeModelId || formIsDefault || !editingProvider)) {
        onSelectModel(res.provider.id);
      }
      setView("list");
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to save model provider.",
      );
    } finally {
      setFormSaving(false);
    }
  };

  const handlePatchProvider = async (
    provider: ModelProviderSnapshot,
    patch: Parameters<typeof patchProvider>[1],
  ) => {
    setBusyId(provider.id);
    setBannerError(null);
    try {
      const res = await patchProvider(provider.id, patch);
      if (res.registry) onRegistryChange(res.registry);
      else await onRefreshRegistry();
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to update model provider.",
      );
    } finally {
      setBusyId(null);
    }
  };

  const handleSetDefault = async (provider: ModelProviderSnapshot) => {
    setBusyId(provider.id);
    setBannerError(null);
    try {
      const res = await setDefaultProvider(provider.id);
      if (res.registry) onRegistryChange(res.registry);
      else await onRefreshRegistry();
      if (provider.available) {
        onSelectModel(provider.id);
      }
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to set default provider.",
      );
    } finally {
      setBusyId(null);
    }
  };

  const handleDelete = async (provider: ModelProviderSnapshot) => {
    setBusyId(provider.id);
    setBannerError(null);
    try {
      const res = await deleteProvider(provider.id);
      setConfirmDeleteId(null);
      if (res.registry) onRegistryChange(res.registry);
      else await onRefreshRegistry();
    } catch (err) {
      setBannerError(
        err instanceof Error ? err.message : "Failed to delete provider.",
      );
    } finally {
      setBusyId(null);
    }
  };

  const summary = useMemo(() => {
    const providers = registry?.providers ?? [];
    const ready = providers.filter((p) => p.enabled && p.available).length;
    return { ready, total: providers.length };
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
          data-provider-drawer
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
          className="wb-dialog fixed left-1/2 top-1/2 z-50 flex max-h-[min(86vh,780px)] w-[calc(100vw-2rem)] max-w-[820px] -translate-x-1/2 -translate-y-1/2 flex-col overflow-hidden rounded-[10px] border border-[var(--pg-line-strong)] bg-[var(--pg-bg)] text-foreground shadow-[0_24px_60px_-20px_var(--pg-shadow)] outline-none max-[639px]:w-[calc(100vw-1rem)]"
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
                  aria-label="Back to providers list"
                  className={cn(
                    "inline-flex size-8 flex-none items-center justify-center rounded-[6px] border border-[var(--pg-line)] text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-foreground",
                    focusRing,
                  )}
                >
                  <ArrowLeft className="size-4" aria-hidden />
                </button>
              ) : (
                <span className="flex size-8 flex-none items-center justify-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] text-[var(--pg-dim)]">
                  <Cpu className="size-4" aria-hidden />
                </span>
              )}
              <div className="min-w-0">
                <DialogPrimitive.Title
                  id="provider-drawer-title"
                  className="truncate font-display text-[15px] font-semibold tracking-[-0.01em]"
                >
                  {view === "list"
                    ? "Model Providers"
                    : editingProvider
                      ? `Edit ${editingProvider.label}`
                      : "Add Model Provider"}
                </DialogPrimitive.Title>
                <DialogPrimitive.Description
                  className={cn(
                    "truncate text-[var(--pg-dim)]",
                    view === "list" ? "font-mono text-[11.5px] tabular-nums" : "text-[12px]",
                  )}
                >
                  {view === "list"
                    ? `${summary.ready}/${summary.total} ready · routes OpenAI-compatible Chat or Responses API per run`
                    : "Configure any OpenAI-compatible endpoint (OpenAI, Azure Foundry, OpenRouter, Ollama, LM Studio)"}
                </DialogPrimitive.Description>
              </div>
            </div>

          <button
            ref={closeBtn}
            type="button"
            onClick={() => onOpenChange(false)}
            aria-label="Close model providers drawer"
            className={cn(
              "order-2 inline-flex size-8 flex-none items-center justify-center rounded-[6px] text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-raised)] hover:text-foreground sm:order-3",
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
                title="Refresh providers"
                aria-label="Refresh model providers"
                className={cn(
                  "inline-flex size-8 items-center justify-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:bg-[var(--pg-raised)] hover:text-foreground disabled:opacity-50",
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
                onClick={openAddForm}
                data-provider-add-open
                className={cn(
                  "inline-flex h-8 items-center gap-1.5 rounded-[6px] bg-primary px-3 text-[12px] font-medium text-primary-foreground transition-opacity hover:opacity-90",
                  focusRing,
                )}
              >
                <Plus className="size-3.5" aria-hidden />
                Add provider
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
              {!registry ? (
                <div className="flex items-center justify-center gap-2 py-12 text-[13px] text-[var(--pg-dim)]">
                  <Loader2 className="size-4 animate-spin" aria-hidden />
                  Loading model providers...
                </div>
              ) : registry.providers.length === 0 ? (
                <div className="rounded-[10px] border border-dashed border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-5 py-8 text-center">
                  <p className="text-[13.5px] font-medium text-foreground">
                    No model providers configured yet
                  </p>
                  <p className="mt-1 text-[12px] text-[var(--pg-dim)]">
                    Add an OpenAI-compatible provider here, seed{" "}
                    <code className="font-mono">Providers:Profiles</code> in{" "}
                    <code className="font-mono">appsettings.json</code>, or set{" "}
                    <code className="font-mono">OPENAI_ENDPOINT</code> /{" "}
                    <code className="font-mono">OPENAI_MODEL</code> /{" "}
                    <code className="font-mono">OPENAI_API_KEY</code>.
                  </p>
                  <button
                    type="button"
                    onClick={openAddForm}
                    className={cn(
                      "mt-4 inline-flex h-8 items-center gap-1.5 rounded-[6px] bg-primary px-3.5 text-[12px] font-medium text-primary-foreground transition-opacity hover:opacity-90",
                      focusRing,
                    )}
                  >
                    <Plus className="size-3.5" aria-hidden />
                    Add provider
                  </button>
                </div>
              ) : (
                registry.providers.map((provider) => {
                  const st = statusStyle(provider);
                  const isBusy = busyId === provider.id;
                  const isActive = activeModelId === provider.id;
                  const cardTest = cardTestResults[provider.id];

                  return (
                    <article
                      key={provider.id}
                      data-provider-card={provider.id}
                      className={cn(
                        "rounded-[10px] border bg-[var(--pg-panel)] transition-colors",
                        isActive
                          ? "border-[var(--wb-violet-line)]"
                          : "border-[var(--pg-line)]",
                      )}
                    >
                      <div className="space-y-2.5 p-3.5">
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
                              {provider.label}
                            </h3>
                            <span className="rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-1.5 py-0 font-mono text-[10.5px] text-[var(--pg-dim)]">
                              {originLabel(provider.origin)}
                            </span>
                            <span
                              className={cn(
                                "rounded-[4px] border px-1.5 py-0 font-mono text-[10.5px]",
                                st.badge,
                              )}
                            >
                              {st.label}
                            </span>
                            {provider.isDefault ? (
                              <span className="inline-flex items-center gap-1 rounded-[4px] border border-[var(--wb-violet-line)] bg-[var(--wb-violet-wash)] px-1.5 py-0 font-mono text-[10.5px] text-[var(--wb-violet)]">
                                <Star className="size-2.5 fill-current" aria-hidden />
                                default
                              </span>
                            ) : null}
                            {isActive ? (
                              <span className="inline-flex items-center gap-1 rounded-[4px] border border-[color-mix(in_srgb,var(--pg-fixed)_38%,transparent)] bg-[color-mix(in_srgb,var(--pg-fixed)_10%,transparent)] px-1.5 py-0 font-mono text-[10.5px] text-[var(--pg-fixed)]">
                                <Check className="size-2.5" aria-hidden />
                                active
                              </span>
                            ) : null}
                          </div>

                          <div className="flex flex-none items-center gap-2">
                            <label
                              className="sr-only"
                              htmlFor={`provider-mode-${provider.id}`}
                            >
                              API mode for {provider.label}
                            </label>
                            <select
                              id={`provider-mode-${provider.id}`}
                              value={provider.apiMode}
                              disabled={isBusy}
                              onChange={(e) =>
                                void handlePatchProvider(provider, {
                                  apiMode: e.target.value as OpenAiApiMode,
                                })
                              }
                              title="OpenAI wire API mode"
                              className={cn(selectCls, "h-7 text-[11.5px]")}
                            >
                              <option value="chat">Chat Completions</option>
                              <option value="responses">Responses API</option>
                            </select>

                            <button
                              type="button"
                              role="switch"
                              aria-checked={provider.enabled}
                              aria-label={`${provider.enabled ? "Disable" : "Enable"} ${provider.label}`}
                              disabled={isBusy}
                              onClick={() =>
                                void handlePatchProvider(provider, {
                                  enabled: !provider.enabled,
                                })
                              }
                              className={cn(
                                "inline-flex flex-none items-center justify-center rounded-[6px] disabled:opacity-60",
                                focusRing,
                              )}
                            >
                              <span
                                aria-hidden
                                className={cn(
                                  "relative inline-flex h-5 w-9 flex-none items-center rounded-full border transition-colors",
                                  provider.enabled
                                    ? "border-primary bg-primary"
                                    : "border-[var(--pg-line-strong)] bg-[var(--pg-surface)]",
                                )}
                              >
                                <span
                                  className={cn(
                                    "inline-block size-3.5 rounded-full shadow transition-transform",
                                    provider.enabled
                                      ? "translate-x-[17px] bg-background"
                                      : "translate-x-[2px] bg-[var(--pg-dim)]",
                                  )}
                                />
                              </span>
                            </button>
                          </div>
                        </div>

                        <div className="flex flex-wrap items-center justify-between gap-2 text-[12px]">
                          <p className="min-w-0 flex-1 truncate font-mono text-[11.5px] text-[var(--pg-dim)]">
                            {provider.model || "(no model)"}
                            {provider.endpointDisplay
                              ? ` · ${provider.endpointDisplay}`
                              : provider.endpoint
                                ? ` · ${provider.endpoint}`
                                : ""}
                            {provider.note ? ` · ${provider.note}` : ""}
                          </p>

                          <div className="flex flex-none flex-wrap items-center gap-1.5">
                            {provider.available && !isActive ? (
                              <button
                                type="button"
                                disabled={isBusy}
                                onClick={() => onSelectModel(provider.id)}
                                className={cn(
                                  "inline-flex h-7 items-center gap-1 rounded-[6px] border border-[var(--pg-line)] px-2 text-[11.5px] font-medium text-foreground transition-colors hover:bg-[var(--pg-raised)] disabled:opacity-50",
                                  focusRing,
                                )}
                              >
                                Use now
                              </button>
                            ) : null}

                            {!provider.isDefault ? (
                              <button
                                type="button"
                                disabled={isBusy}
                                onClick={() => void handleSetDefault(provider)}
                                className={cn(
                                  "inline-flex h-7 items-center gap-1 rounded-[6px] border border-[var(--pg-line)] px-2 text-[11.5px] text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground disabled:opacity-50",
                                  focusRing,
                                )}
                              >
                                <Star className="size-3" aria-hidden />
                                Set default
                              </button>
                            ) : null}

                            <button
                              type="button"
                              disabled={isBusy}
                              onClick={() => void handleTestCardConnection(provider)}
                              className={cn(
                                "inline-flex h-7 items-center gap-1 rounded-[6px] border border-[var(--pg-line)] px-2 text-[11.5px] text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground disabled:opacity-50",
                                focusRing,
                              )}
                            >
                              {isBusy ? (
                                <Loader2 className="size-3 animate-spin" aria-hidden />
                              ) : (
                                <Zap className="size-3 text-[var(--wb-amber)]" aria-hidden />
                              )}
                              Test
                            </button>

                            {provider.origin === "user" ? (
                              <>
                                <button
                                  type="button"
                                  disabled={isBusy}
                                  onClick={() => openEditForm(provider)}
                                  className={cn(
                                    "inline-flex h-7 items-center gap-1 rounded-[6px] border border-[var(--pg-line)] px-2 text-[11.5px] text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:text-foreground disabled:opacity-50",
                                    focusRing,
                                  )}
                                >
                                  <Pencil className="size-3" aria-hidden />
                                  Edit
                                </button>
                                {confirmDeleteId === provider.id ? (
                                  <span className="inline-flex items-center gap-1">
                                    <button
                                      type="button"
                                      disabled={isBusy}
                                      onClick={() => void handleDelete(provider)}
                                      className={cn(
                                        "inline-flex h-7 items-center rounded-[6px] border border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] px-2 text-[11.5px] font-medium text-[var(--wb-red)] hover:opacity-90",
                                        focusRing,
                                      )}
                                    >
                                      Confirm
                                    </button>
                                    <button
                                      type="button"
                                      onClick={() => setConfirmDeleteId(null)}
                                      className={cn(
                                        "inline-flex h-7 items-center rounded-[6px] border border-[var(--pg-line)] px-1.5 text-[11.5px] text-[var(--pg-dim)] hover:text-foreground",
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
                                    onClick={() => setConfirmDeleteId(provider.id)}
                                    aria-label={`Delete ${provider.label}`}
                                    title="Delete provider"
                                    className={cn(
                                      "inline-flex size-7 items-center justify-center rounded-[6px] border border-[var(--pg-line)] text-[var(--pg-dim)] transition-colors hover:border-[var(--wb-red-line)] hover:text-[var(--wb-red)] disabled:opacity-50",
                                      focusRing,
                                    )}
                                  >
                                    <Trash2 className="size-3" aria-hidden />
                                  </button>
                                )}
                              </>
                            ) : null}
                          </div>
                        </div>

                        {!provider.available && provider.unavailableReason ? (
                          <div className="rounded-[6px] border border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] px-2.5 py-1.5 font-mono text-[11.5px] text-[var(--wb-red)]">
                            {provider.unavailableReason}
                          </div>
                        ) : null}

                        {cardTest ? (
                          <div
                            className={cn(
                              "flex items-center justify-between gap-2 rounded-[6px] border px-2.5 py-1.5 text-[11.5px]",
                              cardTest.ok
                                ? "border-[color-mix(in_srgb,var(--pg-fixed)_38%,transparent)] bg-[color-mix(in_srgb,var(--pg-fixed)_10%,transparent)] text-[var(--pg-fixed)]"
                                : "border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] text-[var(--wb-red)]",
                            )}
                          >
                            <span className="min-w-0 flex-1 truncate">
                              {cardTest.ok
                                ? `Connected${cardTest.replyPreview ? ` · "${cardTest.replyPreview}"` : ""}`
                                : cardTest.error || "Connection failed."}
                            </span>
                            <span className="flex-none font-mono text-[11px] tabular-nums opacity-80">
                              {cardTest.durationMs} ms
                            </span>
                          </div>
                        ) : null}
                      </div>
                    </article>
                  );
                })
              )}
            </div>
          ) : (
            <form onSubmit={handleSaveForm} className="space-y-4">
              {!editingProvider ? (
                <div className="space-y-1.5">
                  <span className="block text-[11.5px] font-medium text-[var(--pg-dim)]">
                    Quick presets
                  </span>
                  <div className="flex flex-wrap gap-1.5">
                    {PROVIDER_PRESETS.map((preset) => (
                      <button
                        key={preset.name}
                        type="button"
                        onClick={() => applyPreset(preset)}
                        className={cn(
                          "inline-flex h-7 items-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 text-[11.5px] text-foreground transition-colors hover:border-[var(--pg-line-strong)] hover:bg-[var(--pg-raised)]",
                          focusRing,
                        )}
                      >
                        {preset.name}
                      </button>
                    ))}
                  </div>
                </div>
              ) : null}

              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <div className="space-y-1">
                  <label
                    htmlFor="provider-form-label"
                    className="block text-[12px] font-medium text-foreground"
                  >
                    Display label
                  </label>
                  <input
                    id="provider-form-label"
                    type="text"
                    required
                    value={formLabel}
                    onChange={(e) => setFormLabel(e.target.value)}
                    placeholder="OpenAI GPT-4o"
                    className={inputCls}
                  />
                </div>

                <div className="space-y-1">
                  <label
                    htmlFor="provider-form-model"
                    className="block text-[12px] font-medium text-foreground"
                  >
                    Model ID
                  </label>
                  <input
                    id="provider-form-model"
                    type="text"
                    required
                    value={formModel}
                    onChange={(e) => setFormModel(e.target.value)}
                    placeholder="gpt-4o or qwen3:14b"
                    className={cn(inputCls, "font-mono text-[12px]")}
                  />
                </div>
              </div>

              <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
                <div className="space-y-1 sm:col-span-2">
                  <label
                    htmlFor="provider-form-endpoint"
                    className="block text-[12px] font-medium text-foreground"
                  >
                    OpenAI-compatible endpoint URL
                  </label>
                  <input
                    id="provider-form-endpoint"
                    type="text"
                    required
                    value={formEndpoint}
                    onChange={(e) => setFormEndpoint(e.target.value)}
                    placeholder="https://api.openai.com/v1"
                    className={cn(inputCls, "font-mono text-[12px]")}
                  />
                  <p className="text-[11px] text-[var(--pg-faint)]">
                    Base API URL (e.g.{" "}
                    <code className="font-mono">.../v1</code> or{" "}
                    <code className="font-mono">.../openai/v1</code>). Trailing{" "}
                    <code className="font-mono">/responses</code> or{" "}
                    <code className="font-mono">/chat/completions</code> is stripped automatically.
                  </p>
                </div>

                <div className="space-y-1">
                  <label
                    htmlFor="provider-form-apimode"
                    className="block text-[12px] font-medium text-foreground"
                  >
                    Wire API mode
                  </label>
                  <select
                    id="provider-form-apimode"
                    value={formApiMode}
                    onChange={(e) =>
                      setFormApiMode(e.target.value as OpenAiApiMode)
                    }
                    className={cn(selectCls, "w-full")}
                  >
                    <option value="chat">Chat Completions</option>
                    <option value="responses">Responses API (stateless)</option>
                  </select>
                </div>
              </div>

              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <div className="space-y-1">
                  <label
                    htmlFor="provider-form-apikey"
                    className="block text-[12px] font-medium text-foreground"
                  >
                    API key{" "}
                    <span className="font-normal text-[var(--pg-faint)]">
                      (optional for localhost; supports ${`{ENV_VAR}`})
                    </span>
                  </label>
                  <div className="relative flex items-center">
                    <input
                      id="provider-form-apikey"
                      type={formRevealKey ? "text" : "password"}
                      value={
                        formKeepExistingKey ? PROVIDER_MASK_VALUE : formApiKey
                      }
                      onChange={(e) => {
                        setFormKeepExistingKey(false);
                        setFormApiKey(e.target.value);
                      }}
                      placeholder="sk-... or ${OPENAI_API_KEY}"
                      className={cn(inputCls, "pr-8 font-mono text-[12px]")}
                    />
                    <button
                      type="button"
                      onClick={() => setFormRevealKey((prev) => !prev)}
                      aria-label={formRevealKey ? "Hide API key" : "Show API key"}
                      className={cn(
                        "absolute right-1.5 inline-flex size-6 items-center justify-center rounded-[4px] text-[var(--pg-dim)] hover:text-foreground",
                        focusRing,
                      )}
                    >
                      {formRevealKey ? (
                        <EyeOff className="size-3.5" aria-hidden />
                      ) : (
                        <Eye className="size-3.5" aria-hidden />
                      )}
                    </button>
                  </div>
                </div>

                <div className="space-y-1">
                  <label
                    htmlFor="provider-form-note"
                    className="block text-[12px] font-medium text-foreground"
                  >
                    Picker note{" "}
                    <span className="font-normal text-[var(--pg-faint)]">
                      (optional)
                    </span>
                  </label>
                  <input
                    id="provider-form-note"
                    type="text"
                    value={formNote}
                    onChange={(e) => setFormNote(e.target.value)}
                    placeholder="Auto-derived from host if blank"
                    className={inputCls}
                  />
                </div>
              </div>

              <div className="flex flex-wrap items-center gap-4">
                <label className="inline-flex cursor-pointer items-center gap-2 text-[12.5px] text-foreground">
                  <input
                    type="checkbox"
                    checked={formEnabled}
                    onChange={(e) => setFormEnabled(e.target.checked)}
                    className="size-3.5 accent-[var(--wb-violet)]"
                  />
                  Enabled
                </label>

                <label className="inline-flex cursor-pointer items-center gap-2 text-[12.5px] text-foreground">
                  <input
                    type="checkbox"
                    checked={formIsDefault}
                    onChange={(e) => setFormIsDefault(e.target.checked)}
                    className="size-3.5 accent-[var(--wb-violet)]"
                  />
                  Set as default provider
                </label>
              </div>

              {testResult ? (
                <div
                  className={cn(
                    "space-y-1 rounded-[8px] border p-3 text-[12px]",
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
                          Connected ({testResult.apiMode} · {testResult.model})
                          {testResult.replyPreview
                            ? ` · "${testResult.replyPreview}"`
                            : ""}
                        </span>
                      ) : (
                        testResult.error || "Connection test failed."
                      )}
                    </span>
                    <span className="font-mono text-[11px] text-[var(--pg-dim)] tabular-nums">
                      {testResult.durationMs} ms
                    </span>
                  </div>
                </div>
              ) : null}

              <div className="flex flex-wrap items-center justify-between gap-2 border-t border-[var(--pg-line)] pt-3">
                <button
                  type="button"
                  disabled={formTesting || formSaving}
                  onClick={() => void handleTestFormConnection()}
                  data-provider-test-btn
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
                    data-provider-save-btn
                    className={cn(
                      "inline-flex h-8 items-center gap-1.5 rounded-[6px] bg-primary px-3.5 text-[12.5px] font-medium text-primary-foreground transition-opacity hover:opacity-90 disabled:opacity-50",
                      focusRing,
                    )}
                  >
                    {formSaving ? (
                      <Loader2 className="size-3.5 animate-spin" aria-hidden />
                    ) : null}
                    {editingProvider ? "Save changes" : "Add provider"}
                  </button>
                </div>
              </div>
            </form>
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
            <span className="flex-none">
              ${`{ENV_VAR}`} references are expanded on the .NET backend
            </span>
          </footer>
        ) : null}
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  );
}
