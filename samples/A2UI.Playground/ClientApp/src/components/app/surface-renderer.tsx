"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { z } from "zod";
import { A2UI_ACTIVITY_TYPE } from "@/a2ui/protocol";
import type { A2UISurfaceContent } from "@/a2ui/protocol";
import type {
  ActivityMessageRenderer,
  ActivityMessageRenderProps,
} from "@/lib/agui-client";
import { A2uiSurfaceView } from "@/lib/a2ui-engine";
import { cn } from "@/lib/utils";
import {
  contentCount,
  latestComponents,
  runStore,
  useRunStore,
} from "@/lib/run-store";
import type { A2UIOp } from "@/lib/run-store";
import { useDesignSystem } from "@/design-systems/context";
import { HOST_CLASS } from "@/design-systems/registry";
import { ResizeBox } from "./build-sequence";
import { useDesignSystemRedraw } from "./use-design-system-redraw";
import { useLandingReveal } from "./use-landing-reveal";
import { useUIGeneration } from "./use-ui-generation";

type Props = ActivityMessageRenderProps<A2UISurfaceContent>;

/**
 * The chat's surface renderer, wrapped:
 *  - A2uiSurfaceView renders the surface inside the chat transcript (validation, bindings, actions);
 *  - every operation list is mirrored into the playground store, so the JSON tab,
 *    build log, and live canvas see the operations the chat applied.
 */
function Mirrored(props: Props) {
  const key = props.message?.id ?? "surface";
  const ops = props.content?.operations;
  // The operations can change in place (an activity delta patches the same array, keeping its length, as a
  // template fills its placeholders), so what changed is read from their content, not the array or its length.
  const sig = Array.isArray(ops) ? JSON.stringify(ops) : "";
  const last = useRef("");
  const [hasFrame, setHasFrame] = useState(false);
  useEffect(() => {
    if (!Array.isArray(ops) || !ops.length || sig === last.current) return;
    last.current = sig;
    // A snapshot per version: the store and its readers key on identity, and the live array keeps changing.
    runStore.upsertSurface(
      key,
      JSON.parse(sig) as Array<Record<string, unknown>>,
    );
    setHasFrame(true);
    // `sig` stands for `ops`: the same array can carry new operations.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sig, key]);
  // A run that ended (stopped, failed, or a surface restored from an earlier visit) never fills its
  // pending slots: drop them instead of pulsing forever. The chat says what happened under the surface.
  const halted = useRunStore((s) => {
    const rec = s.surfaces[key];
    if (!rec) return false;
    const run = rec.runId ? s.runs.find((r) => r.id === rec.runId) : undefined;
    return run?.status !== "running";
  });
  const pending = useMemo(
    () =>
      Array.isArray(ops)
        ? latestComponents(ops as unknown as A2UIOp[]).some(
            (c) => c.component === "Blueprint",
          )
        : false,
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [sig],
  );
  const empty = useMemo(
    () => halted && pending && contentCount(ops as unknown as A2UIOp[]) === 0,
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [halted, pending, sig],
  );
  const collapse = halted && pending;
  // transitions.dev UI generation (skeleton) over the surface, once per message, from its first frame.
  const host = useRef<HTMLDivElement>(null);
  // Only the newest surface of a live template run plays the whole drawing: a template's tree arrives at once,
  // which is what the drawing is for. A composed surface streams in, standing as dotted frames that each
  // reveal as their component lands (use-landing-reveal.ts), so it plays no drawing on top of them. Surfaces
  // from earlier messages (history, remounts) show as they are.
  // Decided once, at the first frame: is this host the last surface on the page?
  const [animate, setAnimate] = useState<boolean | null>(null);
  useEffect(() => {
    if (!hasFrame || animate !== null || !host.current) return;
    const all = document.querySelectorAll(".a2-surface-host");
    const run = runStore.current();
    setAnimate(
      all[all.length - 1] === host.current &&
        run?.status === "running" &&
        run.path === "fixed",
    );
  }, [hasFrame, animate]);
  // A design system switch redraws a finished surface on screen; one still streaming takes the new look.
  const runKey = useDesignSystemRedraw(host, {
    base: hasFrame && animate ? key : null,
    enabled: halted && !collapse,
  });
  const generating = useUIGeneration(host, {
    runKey,
    enabled: !collapse,
    mode: "skeleton",
    maxParts: 40,
  });
  useLandingReveal(host, !halted && !generating);
  const ds = useDesignSystem().id;
  return (
    <ResizeBox>
      <div
        ref={host}
        className={cn(
          "a2-surface-host relative",
          HOST_CLASS[ds],
          collapse && "[&_.a2-blueprint]:hidden",
          empty && "hidden",
        )}
        data-ds={ds}
        data-surface-key={key}
        data-build={generating ? "building" : "done"}
        data-halted={collapse || undefined}
      >
        <A2uiSurfaceView {...props} />
      </div>
    </ResizeBox>
  );
}

export const surfaceRenderer: ActivityMessageRenderer<A2UISurfaceContent> = {
  activityType: A2UI_ACTIVITY_TYPE,
  content:
    z.any() as unknown as ActivityMessageRenderer<A2UISurfaceContent>["content"],
  render: Mirrored,
};
