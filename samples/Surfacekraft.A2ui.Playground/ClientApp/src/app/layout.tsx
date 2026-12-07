import "@/vendor/transitions/ui-generation.css";
import "./fonts.css";
import "./globals.css";
import "@/design-systems/design-systems.css";
import { StaticA2uiProvider } from "@/components/app/static-surface";
import { SkipLink } from "@/components/site/site-header";
import { THEME_SCRIPT } from "@/lib/theme-script";

export const metadata = {
  title: "Surfacekraft Playground",
  description:
    "Ask a .NET agent for an interface and watch it write A2UI 1.0, then draw the same answer with the A2UI standard catalog, shadcn/ui, Material 3, or your own components.",
};

export default function RootLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    // The theme script may toggle `dark` before React hydrates, so <html>'s class and color-scheme can differ from the server's.
    <html
      lang="en"
      className="dark font-sans"
      style={{ colorScheme: "dark" }}
      suppressHydrationWarning
    >
      <head>
        <script dangerouslySetInnerHTML={{ __html: THEME_SCRIPT }} />
      </head>
      <body>
        <SkipLink />
        <StaticA2uiProvider>{children}</StaticA2uiProvider>
      </body>
    </html>
  );
}
