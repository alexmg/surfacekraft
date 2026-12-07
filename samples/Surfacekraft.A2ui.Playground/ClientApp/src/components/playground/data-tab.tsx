"use client";

import { useMemo, useState } from "react";
import { Check, Copy, Trash2 } from "lucide-react";
import { JsonView } from "@/components/app/json-view";
import { copyText } from "@/lib/copy-text";
import { latestData, runStore, useRunStore } from "@/lib/run-store";
import { cn } from "@/lib/utils";
import { headerButton } from "./json-editor";

function formatTime(ts: number) {
  try {
    return new Date(ts).toLocaleTimeString([], {
      hour12: false,
      hour: "2-digit",
      minute: "2-digit",
      second: "2-digit",
    });
  } catch {
    return "";
  }
}

/**
 * Live `dataModel` inspector for the selected surface paired with a real-time
 * log of client `userAction` payloads sent to `.NET` (`AguiConversationInspector`).
 */
export function DataTab() {
  const surface = useRunStore((s) =>
    s.selected ? s.surfaces[s.selected] : undefined,
  );
  const actions = useRunStore((s) => s.actions);
  const [copied, setCopied] = useState(false);

  const dataModel = useMemo(
    () => (surface ? latestData(surface.ops) : null),
    [surface],
  );
  const dataJson = useMemo(
    () => (dataModel ? JSON.stringify(dataModel, null, 2) : ""),
    [dataModel],
  );
  const dataKeys = dataModel ? Object.keys(dataModel) : [];
  const newestActions = useMemo(() => [...actions].reverse(), [actions]);

  return (
    <div className="wb-scroll flex h-full min-h-0 flex-col overflow-y-auto">
      {/* Live dataModel section */}
      <section className="flex-none border-b border-[var(--pg-line)]">
        <div className="flex items-center justify-between gap-2 border-b border-[var(--pg-line)] px-5 py-2.5">
          <div className="flex min-w-0 items-center gap-2">
            <h3 className="text-[12.5px] font-semibold text-foreground">
              Live dataModel
            </h3>
            {surface ? (
              <span className="truncate font-mono text-[11.5px] text-[var(--pg-faint)]">
                {surface.surfaceId} · {dataKeys.length}{" "}
                {dataKeys.length === 1 ? "key" : "keys"}
              </span>
            ) : null}
          </div>
          <button
            type="button"
            disabled={!surface || !dataKeys.length}
            onClick={() => {
              if (!dataJson) return;
              void copyText(dataJson).then((ok) => {
                if (!ok) return;
                setCopied(true);
                setTimeout(() => setCopied(false), 1200);
              });
            }}
            className={headerButton}
          >
            {copied ? (
              <Check className="size-3" />
            ) : (
              <Copy className="size-3" />
            )}
            {copied ? "Copied" : "Copy"}
          </button>
        </div>

        <div className="bg-[var(--pg-surface)] p-5">
          {!surface ? (
            <p className="text-[13px] text-muted-foreground">
              No surface selected yet. Build a surface to inspect its bound{" "}
              <code className="font-mono">dataModel</code>.
            </p>
          ) : dataKeys.length === 0 ? (
            <p className="text-[13px] text-[var(--pg-faint)]">
              This surface currently has an empty{" "}
              <code className="font-mono">dataModel</code>. Prompts with forms,
              calculators, or <code className="font-mono">$/path</code>{" "}
              bindings populate live state here.
            </p>
          ) : (
            <JsonView value={dataModel} />
          )}
        </div>
      </section>

      {/* Client userAction stream */}
      <section className="flex min-h-0 flex-1 flex-col">
        <div className="flex flex-none items-center justify-between gap-2 border-b border-[var(--pg-line)] px-5 py-2.5">
          <div className="flex items-center gap-2">
            <h3 className="text-[12.5px] font-semibold text-foreground">
              Client actions
            </h3>
            <span className="rounded-[4px] border border-[var(--pg-line)] px-1.5 py-0 font-mono text-[11px] text-[var(--pg-dim)] tabular-nums">
              {actions.length}
            </span>
          </div>
          {actions.length > 0 ? (
            <button
              type="button"
              onClick={() => runStore.clearActions()}
              className={headerButton}
              title="Clear recorded client actions"
            >
              <Trash2 className="size-3" />
              Clear
            </button>
          ) : null}
        </div>

        <div className="flex-1 p-5">
          {newestActions.length === 0 ? (
            <p className="text-[13px] leading-relaxed text-[var(--pg-faint)]">
              No <code className="font-mono">userAction</code> events yet. Click
              a button or submit a form in a rendered surface to inspect the
              action payload sent to{" "}
              <code className="font-mono">Surfacekraft.A2ui.Hosting.AgUi</code>.
            </p>
          ) : (
            <ol className="space-y-3" data-action-log>
              {newestActions.map((act) => {
                const forSelected =
                  !!surface?.surfaceId && act.surfaceId === surface.surfaceId;
                return (
                  <li
                    key={act.id}
                    className={cn(
                      "rounded-[8px] border px-3.5 py-2.5",
                      forSelected
                        ? "border-[var(--pg-line-strong)] bg-[var(--pg-panel)]"
                        : "border-[var(--pg-line)] bg-[var(--pg-panel)]",
                    )}
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="flex min-w-0 items-center gap-1.5">
                        <span className="rounded-[4px] bg-[var(--wb-blue-wash)] px-1.5 py-0.5 font-mono text-[11.5px] font-medium text-[var(--pg-data)]">
                          {act.name}
                        </span>
                        {act.sourceComponentId ? (
                          <span className="truncate font-mono text-[11.5px] text-muted-foreground">
                            #{act.sourceComponentId}
                          </span>
                        ) : null}
                      </div>
                      <span className="font-mono text-[11px] text-[var(--pg-faint)] tabular-nums">
                        {act.surfaceId ? `${act.surfaceId} · ` : ""}
                        {formatTime(act.timestamp)}
                      </span>
                    </div>
                    <div className="mt-2 overflow-x-auto rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] p-2.5">
                      <JsonView value={act.context ?? act.payload} />
                    </div>
                  </li>
                );
              })}
            </ol>
          )}
        </div>
      </section>
    </div>
  );
}
