"use client";

import {
  Children,
  createContext,
  useContext,
  useEffect,
  useId,
  useRef,
  useState,
} from "react";
import type { CSSProperties, ReactNode } from "react";
import { ChevronLeft, ChevronRight, X } from "lucide-react";
import { asArray } from "@/a2ui/catalog/renderers/format";
import { useA2uiAccessibility } from "@/lib/a2ui-engine";
import {
  containerStyle,
  num,
  resolveBorderColor,
  resolveSize,
  resolveSpace,
  str,
} from "./style-utils";

type P = Record<string, unknown>;

function useVisibleCallback(onVisible: unknown) {
  const firedRef = useRef(false);
  const elRef = useRef<HTMLDivElement | null>(null);
  useEffect(() => {
    if (typeof onVisible !== "function" || firedRef.current) return;
    const fn = onVisible as () => void;
    if (typeof IntersectionObserver === "undefined" || !elRef.current) {
      firedRef.current = true;
      fn();
      return;
    }
    const obs = new IntersectionObserver(
      (entries) => {
        if (!firedRef.current && entries.some((e) => e.isIntersecting)) {
          firedRef.current = true;
          fn();
          obs.disconnect();
        }
      },
      { threshold: 0.1 },
    );
    obs.observe(elRef.current);
    return () => obs.disconnect();
  }, [onVisible]);
  return elRef;
}

const CarouselItemWidthContext = createContext<string | undefined>(undefined);

function BoxComponent(p: P) {
  const aria = useA2uiAccessibility();
  const ref = useVisibleCallback(p.onVisible);
  const style = containerStyle(p, {
    display: "flex",
    direction: "column",
    gap: "8px",
  });
  return (
    <div
      ref={ref}
      role={typeof p.role === "string" ? p.role : undefined}
      {...aria}
      style={style}
    >
      {p.children as ReactNode}
    </div>
  );
}

function ColumnComponent(p: P) {
  const aria = useA2uiAccessibility();
  const ref = useVisibleCallback(p.onVisible);
  const style = containerStyle(p, {
    display: "flex",
    direction: "column",
    gap: "12px",
  });
  return (
    <div
      ref={ref}
      role={typeof p.role === "string" ? p.role : undefined}
      {...aria}
      style={style}
    >
      {p.children as ReactNode}
    </div>
  );
}

function RowComponent(p: P) {
  const aria = useA2uiAccessibility();
  const ref = useVisibleCallback(p.onVisible);
  const style = containerStyle(p, {
    display: "flex",
    direction: "row",
    gap: "8px",
    align: "center",
  });
  return (
    <div
      ref={ref}
      role={typeof p.role === "string" ? p.role : undefined}
      {...aria}
      style={style}
    >
      {p.children as ReactNode}
    </div>
  );
}

function GridComponent(p: P) {
  const aria = useA2uiAccessibility();
  const ref = useVisibleCallback(p.onVisible);
  const style = containerStyle(p, {
    display: "grid",
    gap: "12px",
  });

  const numericCols =
    typeof p.columns === "number" && p.columns > 0
      ? Math.floor(p.columns)
      : null;

  if (numericCols === 4) {
    // 4-column grids collapse cleanly 4 -> 2 -> 1 by container width so 4-KPI rows never strand a 3+1 orphan.
  } else if (numericCols !== null) {
    const gapExpr =
      typeof style.gap === "number"
        ? `${style.gap}px`
        : typeof style.gap === "string" && style.gap
          ? style.gap
          : "12px";
    const minTrack = numericCols >= 3 ? "144px" : "200px";
    style.gridTemplateColumns =
      numericCols <= 1
        ? "minmax(0, 1fr)"
        : `repeat(auto-fit, minmax(min(100%, max(${minTrack}, calc((100% - ${numericCols - 1} * ${gapExpr}) / ${numericCols}))), 1fr))`;
  } else if (typeof p.columns === "string" && p.columns) {
    style.gridTemplateColumns = p.columns;
  } else if (p.minChildWidth != null) {
    const min =
      typeof p.minChildWidth === "number"
        ? `${p.minChildWidth}px`
        : String(p.minChildWidth);
    style.gridTemplateColumns = `repeat(auto-fit, minmax(${min}, 1fr))`;
  } else {
    style.gridTemplateColumns = "repeat(auto-fit, minmax(180px, 1fr))";
  }

  if (typeof p.rows === "number" && p.rows > 0) {
    style.gridTemplateRows = `repeat(${p.rows}, auto)`;
  } else if (typeof p.rows === "string" && p.rows) {
    style.gridTemplateRows = p.rows;
  }

  if (numericCols === 4) {
    return (
      <div className="@container w-full min-w-0">
        <div
          ref={ref}
          role={typeof p.role === "string" ? p.role : undefined}
          {...aria}
          className="grid grid-cols-1 @[290px]:grid-cols-2 @[600px]:grid-cols-4"
          style={style}
        >
          {p.children as ReactNode}
        </div>
      </div>
    );
  }

  return (
    <div
      ref={ref}
      role={typeof p.role === "string" ? p.role : undefined}
      {...aria}
      style={style}
    >
      {p.children as ReactNode}
    </div>
  );
}

function GridItemComponent(p: P) {
  const aria = useA2uiAccessibility();
  const ref = useVisibleCallback(p.onVisible);
  const style = containerStyle(p, {
    display: "flex",
    direction: "column",
    gap: "8px",
  });
  if (typeof p.span === "number" && p.span > 0) {
    style.gridColumn = `span ${p.span} / span ${p.span}`;
  }
  if (typeof p.rowSpan === "number" && p.rowSpan > 0) {
    style.gridRow = `span ${p.rowSpan} / span ${p.rowSpan}`;
  }
  return (
    <div ref={ref} {...aria} style={style}>
      {p.children as ReactNode}
    </div>
  );
}

function CardComponent(p: P) {
  const aria = useA2uiAccessibility();
  const ref = useVisibleCallback(p.onVisible);
  const variant = str(p.variant);
  const style = containerStyle(p, {
    display: "flex",
    direction: "column",
    gap: "12px",
  });

  if (!style.background) {
    style.background =
      variant === "secondary"
        ? "var(--a2ui-color-surface-secondary, var(--a2-well))"
        : variant === "elevated"
          ? "var(--a2ui-color-surface-elevated, var(--a2-surface))"
          : "var(--a2ui-color-surface, var(--a2-surface))";
  }
  if (!style.border && p.border !== false) {
    style.border = `1px solid ${resolveBorderColor(p.borderColor)}`;
  }
  if (!style.borderRadius) {
    style.borderRadius = "var(--a2ui-radius-lg, 14px)";
  }
  if (!p.flush && style.padding === undefined) {
    style.padding =
      p.size === "sm" ? "12px" : p.size === "lg" ? "20px" : "16px";
  }
  if (!style.boxShadow && (variant === "elevated" || p.shadowStyle)) {
    style.boxShadow =
      "var(--a2ui-shadow-md, 0 8px 24px rgba(15, 23, 42, 0.08))";
  } else if (!style.boxShadow && variant !== "flat") {
    style.boxShadow = "var(--a2ui-shadow-sm, 0 1px 2px rgba(15, 23, 42, 0.04))";
  }
  style.color = "var(--a2ui-color-text-default, inherit)";

  return (
    <div
      ref={ref}
      role={typeof p.role === "string" ? p.role : undefined}
      {...aria}
      style={style}
    >
      {(p.child as ReactNode) ?? (p.children as ReactNode)}
    </div>
  );
}

function FlowComponent(p: P) {
  const aria = useA2uiAccessibility();
  const ref = useVisibleCallback(p.onVisible);
  const cols = num(p.columns) ?? 3;
  const style = containerStyle(p, {
    display: p.layout === "row" ? "flex" : "grid",
    direction: "row",
    gap: "12px",
  });
  if (style.display === "grid") {
    style.gridTemplateColumns = `repeat(${Math.max(1, cols)}, minmax(0, 1fr))`;
    if (typeof p.rows === "number" && p.rows > 0) {
      style.gridTemplateRows = `repeat(${p.rows}, auto)`;
    }
  } else {
    style.flexWrap = "wrap";
  }
  return (
    <div ref={ref} {...aria} style={style}>
      {p.children as ReactNode}
    </div>
  );
}

function FlowItemComponent(p: P) {
  const aria = useA2uiAccessibility();
  const ref = useVisibleCallback(p.onVisible);
  const style = containerStyle(p, {
    display: "flex",
    direction: "column",
    gap: "8px",
  });
  if (typeof p.span === "number" && p.span > 0) {
    style.gridColumn = `span ${p.span} / span ${p.span}`;
  }
  if (typeof p.rowSpan === "number" && p.rowSpan > 0) {
    style.gridRow = `span ${p.rowSpan} / span ${p.rowSpan}`;
  }
  return (
    <div ref={ref} {...aria} style={style}>
      {p.children as ReactNode}
    </div>
  );
}

function CarouselComponent(p: P) {
  const aria = useA2uiAccessibility();
  const trackRef = useRef<HTMLDivElement | null>(null);
  const visible = num(p.visibleItems);
  const showArrows = p.showArrows !== false;
  const childCount = Children.count(p.children as ReactNode);
  const activeProp = num(p.activeIndex);
  const [localIndex, setLocalIndex] = useState(activeProp ?? 0);
  const current = activeProp ?? localIndex;

  useEffect(() => {
    if (activeProp !== undefined && trackRef.current) {
      const child = trackRef.current.children[activeProp] as
        | HTMLElement
        | undefined;
      child?.scrollIntoView({ behavior: "smooth", inline: "start", block: "nearest" });
    }
  }, [activeProp]);

  const setActiveIndex =
    typeof p.setActiveIndex === "function"
      ? (p.setActiveIndex as (n: number) => void)
      : undefined;

  const step = (dir: -1 | 1) => {
    const next = Math.max(0, Math.min(Math.max(0, childCount - 1), current + dir));
    setLocalIndex(next);
    setActiveIndex?.(next);
    if (trackRef.current) {
      const el = trackRef.current;
      const slide = el.children[next] as HTMLElement | undefined;
      if (slide) {
        el.scrollTo({ left: slide.offsetLeft, behavior: "smooth" });
      } else {
        el.scrollBy({ left: dir * Math.max(240, el.clientWidth * 0.75), behavior: "smooth" });
      }
    }
  };

  const itemWidth =
    visible && visible > 0
      ? `calc((100% - ${(visible - 1) * 12}px) / ${visible})`
      : "min(280px, 82%)";

  return (
    <div
      role="region"
      aria-roledescription="carousel"
      aria-label={str(p.label) || "Carousel"}
      {...aria}
      className="relative flex w-full min-w-0 flex-col gap-2"
    >
      <div className="flex items-center justify-between gap-2">
        {p.label ? (
          <span
            className="text-[12.5px] font-medium"
            style={{ color: "var(--a2ui-color-text-secondary, var(--muted-foreground))" }}
          >
            {str(p.label)}
          </span>
        ) : (
          <span />
        )}
        {showArrows && childCount > 1 ? (
          <div className="flex items-center gap-1">
            <button
              type="button"
              onClick={() => step(-1)}
              aria-label={str(p.previousLabel) || "Previous"}
              className="grid size-7 place-items-center rounded-full border transition hover:opacity-85"
              style={{
                borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
                background: "var(--a2ui-color-surface, var(--a2-surface))",
                color: "var(--a2ui-color-text-default, currentColor)",
              }}
            >
              <ChevronLeft className="size-3.5" />
            </button>
            <button
              type="button"
              onClick={() => step(1)}
              aria-label={str(p.nextLabel) || "Next"}
              className="grid size-7 place-items-center rounded-full border transition hover:opacity-85"
              style={{
                borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
                background: "var(--a2ui-color-surface, var(--a2-surface))",
                color: "var(--a2ui-color-text-default, currentColor)",
              }}
            >
              <ChevronRight className="size-3.5" />
            </button>
          </div>
        ) : null}
      </div>
      <CarouselItemWidthContext.Provider value={itemWidth}>
        <div
          ref={trackRef}
          className="flex w-full min-w-0 gap-3 overflow-x-auto pb-1 [scrollbar-width:thin]"
          style={{
            scrollSnapType:
              p.snap === "none" ? "none" : `x ${str(p.snap) || "mandatory"}`,
            gap: resolveSpace(p.gap) ?? "12px",
          }}
        >
          {p.children as ReactNode}
        </div>
      </CarouselItemWidthContext.Provider>
    </div>
  );
}

function CarouselItemComponent(p: P) {
  const aria = useA2uiAccessibility();
  const widthFromParent = useContext(CarouselItemWidthContext);
  const style = containerStyle(p, {
    display: "flex",
    direction: "column",
    gap: "8px",
  });
  style.flex = style.flex ?? `0 0 ${widthFromParent ?? "260px"}`;
  style.scrollSnapAlign = "start";
  if (!style.background) {
    style.background = "var(--a2ui-color-surface, var(--a2-surface))";
  }
  if (!style.border && p.border !== false) {
    style.border = `1px solid ${resolveBorderColor(p.borderColor)}`;
  }
  if (!style.borderRadius) {
    style.borderRadius = "var(--a2ui-radius-lg, 10px)";
  }
  if (!p.flush && style.padding === undefined) {
    style.padding = "14px";
  }
  return (
    <div {...aria} style={style}>
      {p.children as ReactNode}
    </div>
  );
}

function CarouselMediaItemComponent(p: P) {
  const aria = useA2uiAccessibility();
  const widthFromParent = useContext(CarouselItemWidthContext);
  const [open, setOpen] = useState(false);
  const url = str(p.url);
  const desc = str(p.description);
  const href = str(p.href);
  const onClick = p.onClick as (() => void) | undefined;

  const style: CSSProperties = {
    flex: `0 0 ${widthFromParent ?? "260px"}`,
    scrollSnapAlign: "start",
    border: `1px solid ${resolveBorderColor(p.borderColor)}`,
    borderRadius: "var(--a2ui-radius-lg, 10px)",
    background: "var(--a2ui-color-surface, var(--a2-surface))",
    overflow: "hidden",
  };

  const handleOpen = () => {
    if (href && /^https?:\/\//i.test(href)) {
      window.open(href, "_blank", "noopener,noreferrer");
      return;
    }
    if (onClick) {
      onClick();
      return;
    }
    if (p.lightbox !== false && url) setOpen(true);
  };

  return (
    <>
      <figure {...aria} style={style} className="group flex flex-col">
        {url ? (
          <button
            type="button"
            onClick={handleOpen}
            className="block w-full overflow-hidden text-left"
          >
            {/* eslint-disable-next-line @next/next/no-img-element */}
            <img
              src={url}
              alt={desc}
              className="aspect-[16/10] w-full object-cover transition duration-300 group-hover:scale-[1.02]"
            />
          </button>
        ) : null}
        {desc || p.children ? (
          <figcaption className="flex flex-col gap-1 px-3 py-2 text-[12px]">
            {desc ? (
              <span style={{ color: "var(--a2ui-color-text-secondary, var(--muted-foreground))" }}>
                {desc}
              </span>
            ) : null}
            {p.children as ReactNode}
          </figcaption>
        ) : null}
      </figure>
      {open ? (
        <div
          className="fixed inset-0 z-50 grid place-items-center bg-black/80 p-4"
          onClick={() => setOpen(false)}
        >
          <button
            type="button"
            aria-label="Close image"
            className="absolute right-4 top-4 rounded-full bg-white/10 p-2 text-white hover:bg-white/20"
            onClick={() => setOpen(false)}
          >
            <X className="size-4" />
          </button>
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img
            src={url}
            alt={desc}
            className="max-h-[85vh] max-w-[90vw] rounded-lg object-contain"
          />
        </div>
      ) : null}
    </>
  );
}

function SpacerComponent(p: P) {
  const min = resolveSpace(p.minSize);
  return (
    <div
      aria-hidden="true"
      style={{
        minWidth: min,
        minHeight: min,
        flexShrink: 0,
        flexGrow: min === undefined ? 1 : 0,
      }}
    />
  );
}

function DividerComponent(p: P) {
  const vertical = p.axis === "vertical";
  const weight = num(p.weight) ?? num(p.size) ?? 1;
  const spacing = resolveSpace(p.spacing);
  const color = p.color ? resolveBorderColor(p.color) : "var(--a2ui-color-border-default, var(--a2-line))";

  if (vertical) {
    return (
      <div
        role="separator"
        aria-orientation="vertical"
        style={{
          width: `${weight}px`,
          alignSelf: "stretch",
          background: color,
          marginInline: spacing ?? "8px",
        }}
      />
    );
  }
  return (
    <hr
      role="separator"
      aria-orientation="horizontal"
      style={{
        border: 0,
        height: `${weight}px`,
        width: "100%",
        background: color,
        marginBlock: p.flush ? 0 : (spacing ?? "4px"),
      }}
    />
  );
}

type TabEntry = { title?: string; label?: string; content?: ReactNode };

function TabsComponent(p: P) {
  const aria = useA2uiAccessibility();
  const baseId = useId();
  const rawTabs = asArray<TabEntry>(p.tabs);
  const controlledIdx = num(p.selectedIndex);
  const [localIdx, setLocalIdx] = useState(controlledIdx ?? 0);
  const idx = controlledIdx ?? localIdx;
  const setSelectedIndex =
    typeof p.setSelectedIndex === "function"
      ? (p.setSelectedIndex as (i: number) => void)
      : undefined;

  const safeIdx =
    rawTabs.length > 0 ? Math.min(Math.max(0, idx), rawTabs.length - 1) : 0;
  const activeTab = rawTabs[safeIdx];

  return (
    <div
      {...aria}
      className="flex w-full min-w-0 flex-col gap-3"
      style={{
        flexGrow: typeof p.weight === "number" ? p.weight : undefined,
      }}
    >
      <div
        role="tablist"
        className="flex flex-wrap items-center gap-1 border-b pb-0"
        style={{
          borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
        }}
      >
        {rawTabs.map((t, i) => {
          const active = i === safeIdx;
          const label = str(t.title ?? t.label) || `Tab ${i + 1}`;
          return (
            <button
              key={`${label}-${i}`}
              id={`${baseId}-tab-${i}`}
              role="tab"
              type="button"
              aria-selected={active}
              aria-controls={`${baseId}-panel-${i}`}
              onClick={() => {
                setLocalIdx(i);
                setSelectedIndex?.(i);
              }}
              className="relative px-3 py-2 text-[13px] font-medium transition-colors"
              style={{
                color: active
                  ? "var(--a2ui-color-text-default, currentColor)"
                  : "var(--a2ui-color-text-secondary, var(--muted-foreground))",
                borderBottom: active
                  ? "2px solid var(--a2ui-color-accent, var(--a2-accent))"
                  : "2px solid transparent",
                marginBottom: "-1px",
              }}
            >
              {label}
            </button>
          );
        })}
      </div>
      {activeTab ? (
        <div
          id={`${baseId}-panel-${safeIdx}`}
          role="tabpanel"
          aria-labelledby={`${baseId}-tab-${safeIdx}`}
          className="min-w-0"
        >
          {activeTab.content ?? null}
        </div>
      ) : null}
    </div>
  );
}

export const layoutStandardRenderers = {
  Box: BoxComponent,
  Column: ColumnComponent,
  Row: RowComponent,
  Grid: GridComponent,
  GridItem: GridItemComponent,
  Card: CardComponent,
  Flow: FlowComponent,
  FlowItem: FlowItemComponent,
  Carousel: CarouselComponent,
  CarouselItem: CarouselItemComponent,
  CarouselMediaItem: CarouselMediaItemComponent,
  Spacer: SpacerComponent,
  Divider: DividerComponent,
  Tabs: TabsComponent,
};
