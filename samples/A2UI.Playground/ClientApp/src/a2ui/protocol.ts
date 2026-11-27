/**
 * A2UI 1.0 wire protocol constants, types, and operation validator.
 *
 * Framework-free: safe to import from both Node scripts (`export-catalog.ts`),
 * Next.js server components, and React client components.
 */

export const A2UI_VERSION = "1.0" as const;
export const A2UI_ROOT_ID = "root" as const;
export const A2UI_ACTIVITY_TYPE = "a2ui-surface" as const;
export const A2UI_CHAT_TARGET = "chat" as const;

export const a2uiSurfaceMessageId = (surfaceId: string) =>
  `a2ui:${surfaceId}` as const;

export const A2UI_CHILD_LIST_MARK = "@a2ui/ChildList" as const;
export const A2UI_COMPONENT_ID_MARK = "@a2ui/ComponentId" as const;

export const A2UI_COMPONENT_ENVELOPE_KEYS = new Set([
  "catalogId",
  "accessibility",
  "metadata",
]);

export type DataBinding = { "@path": string };
export type FunctionCall = {
  "@call": string;
  args?: Record<string, unknown>;
};
export type ActionBinding =
  | { event: { name: string; context?: Record<string, unknown> } }
  | { functionCall: FunctionCall };

export type ChildListTemplate = {
  componentId: string;
  path: string;
};
export type ChildListValue = string[] | ChildListTemplate;

export type A2UIComponentNode = {
  id: string;
  component: string;
  catalogId?: string;
  accessibility?: Record<string, unknown>;
  metadata?: Record<string, unknown>;
  [prop: string]: unknown;
};

export type A2UIOperationKind =
  | "createSurface"
  | "updateComponents"
  | "updateDataModel"
  | "deleteSurface";

export type A2UIOperation = {
  version?: string;
  createSurface?: {
    surfaceId: string;
    catalogId: string;
    components?: A2UIComponentNode[];
    dataModel?: Record<string, unknown>;
    theme?: Record<string, unknown>;
    sendDataModel?: boolean;
  };
  updateComponents?: {
    surfaceId: string;
    components: A2UIComponentNode[];
  };
  updateDataModel?: {
    surfaceId: string;
    path?: string;
    value?: unknown;
  };
  deleteSurface?: {
    surfaceId: string;
  };
};

export type A2UISurfaceContent = {
  surfaceId: string;
  target?: string;
  catalogId?: string;
  operations: A2UIOperation[];
  status?: "streaming" | "ready";
  rejected?: unknown[];
};

const isPlainObject = (v: unknown): v is Record<string, unknown> =>
  !!v && typeof v === "object" && !Array.isArray(v);

export function isPathBinding(value: unknown): value is DataBinding {
  return (
    isPlainObject(value) &&
    typeof value["@path"] === "string" &&
    Object.keys(value).length === 1
  );
}

export function isCallBinding(value: unknown): value is FunctionCall {
  return isPlainObject(value) && typeof value["@call"] === "string";
}

export function isActionBinding(value: unknown): value is ActionBinding {
  if (!isPlainObject(value)) return false;
  if (isPlainObject(value.event) && typeof value.event.name === "string") {
    return true;
  }
  if (isPlainObject(value.functionCall) && isCallBinding(value.functionCall)) {
    return true;
  }
  return false;
}

const OP_KINDS: readonly A2UIOperationKind[] = [
  "createSurface",
  "updateComponents",
  "updateDataModel",
  "deleteSurface",
];

export function getOperationKind(op: unknown): A2UIOperationKind | undefined {
  if (!isPlainObject(op)) return undefined;
  for (const kind of OP_KINDS) {
    if (op[kind] !== undefined) return kind;
  }
  return undefined;
}

export function getOperationSurfaceId(op: unknown): string | undefined {
  if (!isPlainObject(op)) return undefined;
  const kind = getOperationKind(op);
  if (!kind) return undefined;
  const payload = op[kind];
  if (!isPlainObject(payload)) return undefined;
  return typeof payload.surfaceId === "string" ? payload.surfaceId : undefined;
}

export type ManifestComponentSpec = {
  description?: string;
  props?: {
    type?: string;
    properties?: Record<string, unknown>;
    required?: string[];
    additionalProperties?: boolean | Record<string, unknown>;
  };
  events?: Record<string, { description?: string }>;
  slots?: Record<string, "single" | "multiple">;
  writable?: readonly string[];
  parameterOrder?: string[];
};

export type CatalogManifest = {
  catalogId?: string;
  catalogIds?: string[];
  components: Record<string, ManifestComponentSpec>;
};

export type ValidateOperationOptions = {
  manifest: CatalogManifest;
  knownSurfaces?: ReadonlySet<string>;
  createdSurfaces?: ReadonlySet<string>;
};

export type ValidateOperationResult =
  | { ok: true }
  | { ok: false; reason: string };

export function validateOperation(
  op: unknown,
  options: ValidateOperationOptions,
): ValidateOperationResult {
  if (!isPlainObject(op)) {
    return { ok: false, reason: "operation must be a JSON object" };
  }
  if (op.version !== A2UI_VERSION) {
    return {
      ok: false,
      reason: `expected version "${A2UI_VERSION}", got ${JSON.stringify(op.version)}`,
    };
  }
  const present = OP_KINDS.filter((k) => op[k] !== undefined);
  if (present.length !== 1) {
    return {
      ok: false,
      reason:
        present.length === 0
          ? `missing operation body (${OP_KINDS.join(", ")})`
          : `expected exactly one operation key, found ${present.join(", ")}`,
    };
  }
  const kind = present[0];
  const body = op[kind];
  if (!isPlainObject(body)) {
    return { ok: false, reason: `${kind} must be an object` };
  }
  const surfaceId = body.surfaceId;
  if (typeof surfaceId !== "string" || !surfaceId.trim()) {
    return { ok: false, reason: `${kind}.surfaceId must be a non-empty string` };
  }

  const { manifest, knownSurfaces, createdSurfaces } = options;

  if (kind === "createSurface") {
    if (createdSurfaces?.has(surfaceId)) {
      return {
        ok: false,
        reason: `surface "${surfaceId}" was already created`,
      };
    }
    const catalogId = body.catalogId;
    if (typeof catalogId !== "string" || !catalogId.trim()) {
      return {
        ok: false,
        reason: `createSurface.catalogId must be a non-empty string`,
      };
    }
    const allowedIds = new Set<string>(manifest.catalogIds ?? []);
    if (manifest.catalogId) allowedIds.add(manifest.catalogId);
    if (allowedIds.size > 0 && !allowedIds.has(catalogId)) {
      return {
        ok: false,
        reason: `unknown catalogId "${catalogId}" (expected ${[...allowedIds].join(" or ")})`,
      };
    }
  } else {
    if (knownSurfaces && !knownSurfaces.has(surfaceId)) {
      return {
        ok: false,
        reason: `unknown surface "${surfaceId}" (must be created with createSurface first)`,
      };
    }
  }

  if (kind === "updateComponents" && !Array.isArray(body.components)) {
    return {
      ok: false,
      reason: "updateComponents.components must be an array",
    };
  }

  if (kind === "updateDataModel") {
    if (body.path !== undefined && typeof body.path !== "string") {
      return { ok: false, reason: "updateDataModel.path must be a string" };
    }
  }

  const rawComponents =
    (kind === "createSurface" || kind === "updateComponents") &&
    body.components !== undefined
      ? body.components
      : undefined;

  if (rawComponents !== undefined) {
    if (!Array.isArray(rawComponents)) {
      return { ok: false, reason: `${kind}.components must be an array` };
    }
    for (let i = 0; i < rawComponents.length; i++) {
      const node = rawComponents[i];
      if (!isPlainObject(node)) {
        return { ok: false, reason: `components[${i}] must be an object` };
      }
      if (typeof node.id !== "string" || !node.id.trim()) {
        return {
          ok: false,
          reason: `components[${i}].id must be a non-empty string`,
        };
      }
      if (typeof node.component !== "string" || !node.component.trim()) {
        return {
          ok: false,
          reason: `component "${node.id}": missing component type`,
        };
      }
      const spec = manifest.components[node.component];
      if (!spec) {
        return {
          ok: false,
          reason: `component "${node.id}": unknown component "${node.component}"`,
        };
      }
      const allowedProps = new Set<string>([
        "id",
        "component",
        ...A2UI_COMPONENT_ENVELOPE_KEYS,
        ...Object.keys(spec.props?.properties ?? {}),
        ...Object.keys(spec.slots ?? {}),
        ...Object.keys(spec.events ?? {}),
      ]);
      const allowAdditional = spec.props?.additionalProperties === true;
      if (!allowAdditional) {
        for (const key of Object.keys(node)) {
          if (!allowedProps.has(key)) {
            return {
              ok: false,
              reason: `component "${node.id}": unknown prop "${key}"`,
            };
          }
        }
      }
      for (const req of spec.props?.required ?? []) {
        if (node[req] === undefined) {
          return {
            ok: false,
            reason: `component "${node.id}": missing required prop "${req}"`,
          };
        }
      }
    }
  }

  return { ok: true };
}
