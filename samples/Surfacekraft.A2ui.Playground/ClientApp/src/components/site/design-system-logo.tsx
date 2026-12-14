import { Puzzle } from "lucide-react";
import type { DesignSystemId } from "@/design-systems/registry";
import { cn } from "@/lib/utils";
import { MaterialMark, ShadcnMark, SurfacekraftMark } from "./brand";

/**
 * Each design system as its own mark: Surfacekraft's emblem, Material 3's blue tile,
 * shadcn/ui in ink (its brand is black and white), and your own components as a puzzle piece. The colours
 * are marked important: menus style their icons dim, and a logo keeps its own colour.
 */
export function DesignSystemLogo({
  id,
  className,
}: {
  id: DesignSystemId;
  className?: string;
}) {
  const cls = cn("flex-none", className);
  switch (id) {
    case "surfacekraft":
      return (
        <SurfacekraftMark
          className={cn(cls, "!text-[#4338ca] dark:!text-[#38bdf8] !opacity-100")}
        />
      );
    case "shadcn":
      return (
        <ShadcnMark className={cn(cls, "!text-foreground !opacity-100")} />
      );
    case "material":
      return <MaterialMark className={cn(cls, "!opacity-100")} />;
    default:
      return (
        <Puzzle
          aria-hidden
          strokeWidth={1.75}
          className={cn(
            cls,
            "!text-[#0b5cff] !opacity-100 dark:!text-[#7aa2ff]",
          )}
        />
      );
  }
}
