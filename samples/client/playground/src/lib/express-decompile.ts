import {
  CatalogConfig,
  ExpressDecompiler,
  InMemoryCatalogProvider,
} from "@a2ui/agent";
import type { AgentToRendererMessage } from "@a2ui/agent";
import inference from "@/a2ui/export/inference-catalog.json";

let decompiler: ExpressDecompiler | undefined;

/** Decompile A2UI 1.0 messages into A2UI Express lines for documentation previews. */
export function toExpress(messages: AgentToRendererMessage[]): string {
  if (!decompiler) {
    const config = new CatalogConfig(
      new InMemoryCatalogProvider(
        inference as unknown as Record<string, unknown>,
      ).load(),
    );
    decompiler = new ExpressDecompiler(config.catalog, "1.0");
  }
  return decompiler.decompile(messages);
}
