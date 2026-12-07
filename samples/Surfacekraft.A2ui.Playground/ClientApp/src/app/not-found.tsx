import Link from "next/link";
import { ArrowRight } from "lucide-react";
import { SiteHeader } from "@/components/site/site-header";

export const metadata = { title: "Page not found · A2UI Playground" };

/** Any URL with no page, and any notFound() that no closer segment handles. */
export default function NotFound() {
  return (
    <div className="pg-root min-h-[100dvh] dark:bg-[#0b0e14]">
      <SiteHeader />
      {/* Centred as one block in what is left of the window under the 64px header, like the landing. */}
      <main className="landing-container flex min-h-[calc(100dvh-64px)] flex-col items-center justify-center py-20 text-center">
        <h1 className="font-display text-[36px] font-bold leading-[1.08] tracking-[-0.025em] sm:text-[44px]">
          404 · This page does not exist
        </h1>
        <p className="mt-5 max-w-[56ch] text-[16px] leading-relaxed text-muted-foreground">
          The link may be old, or the address may have a typo. Try one of these
          instead.
        </p>
        <div className="mt-8 flex flex-wrap items-center justify-center gap-3">
          <Link
            href="/playground"
            className="inline-flex h-10 items-center gap-2 rounded-[6px] bg-primary px-4 text-[14px] font-medium text-primary-foreground transition-opacity hover:opacity-90"
          >
            Open the playground <ArrowRight className="size-4" />
          </Link>
          <Link
            href="/components"
            className="inline-flex h-10 items-center rounded-[6px] border border-border bg-card px-4 text-[14px] font-medium transition-colors hover:border-[#94a3b8] hover:bg-secondary dark:hover:border-[#334155]"
          >
            Browse the components
          </Link>
          <Link
            href="/"
            className="inline-flex h-10 items-center rounded-[6px] border border-border bg-card px-4 text-[14px] font-medium transition-colors hover:border-[#94a3b8] hover:bg-secondary dark:hover:border-[#334155]"
          >
            Go to the home page
          </Link>
        </div>
      </main>
    </div>
  );
}
