import type { ManifestComponentSpec } from "@/a2ui/protocol";
import { createA2uiCatalog } from "@/lib/a2ui-engine";
import type { A2uiCatalog, A2uiComponentDefinition } from "@/lib/a2ui-engine";
import standardManifestJson from "./standard-manifest.json";

type RawStandardManifest = {
  catalogId: string;
  components: Record<string, ManifestComponentSpec>;
  functions?: Record<string, unknown>;
  $defs?: Record<string, unknown>;
};

export const standardManifest = standardManifestJson as unknown as RawStandardManifest;

export const STANDARD_CATALOG_ID = standardManifest.catalogId;
export const standardManifestComponents = standardManifest.components;
export const standardManifestFunctions = standardManifest.functions ?? {};
export const standardManifestDefs = standardManifest.$defs ?? {};

const StubComponent = (() => null) as unknown as A2uiComponentDefinition["component"];

/**
 * Node- and server-safe catalog containing all 69 standard A2UI v1.0 specs and
 * 16 standard functions with no-op renderers, for catalog export and docs.
 */
export function createStandardManifestCatalog(
  overrides?: Record<string, Partial<A2uiComponentDefinition>>,
): A2uiCatalog {
  const base = createA2uiCatalog({ id: STANDARD_CATALOG_ID });
  for (const [name, spec] of Object.entries(standardManifestComponents)) {
    const patch = overrides?.[name];
    const def: A2uiComponentDefinition = {
      component: patch?.component ?? StubComponent,
      manifest: spec,
      ...(patch?.slots ?? spec.slots ? { slots: patch?.slots ?? spec.slots } : {}),
      ...(patch?.events ?? spec.events ? { events: patch?.events ?? (spec.events as A2uiComponentDefinition["events"]) } : {}),
      ...(patch?.writable ?? spec.writable ? { writable: patch?.writable ?? spec.writable } : {}),
    };
    base.components.set(name, def);
    base.manifestComponents[name] = spec;
  }
  Object.assign(base.functions, standardManifestFunctions);
  Object.assign(base.defs, standardManifestDefs);
  return base;
}
