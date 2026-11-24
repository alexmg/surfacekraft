import { SiteHeader } from "@/components/site/site-header";
import { PlaygroundClient } from "./playground-client";

export const metadata = {
  title: "A2UI.NET Playground",
  description:
    "Ask a .NET agent for an interface and watch it write A2UI 1.0, one line per component, then draw the same answer with CopilotKit's standard catalog, shadcn/ui, Material 3, or your own components.",
};

/** The workbench: the site's front door, at / and at /playground. */
export default function PlaygroundPage() {
  return (
    <div className="pg-root wb-page flex h-[100dvh] flex-col overflow-hidden">
      <SiteHeader active="playground" />
      <PlaygroundClient />
    </div>
  );
}
