import type { ComponentType } from "react";
import { z } from "zod";
import {
  A2UI_CHILD_LIST_MARK,
  A2UI_COMPONENT_ID_MARK,
  A2UI_VERSION,
} from "@/a2ui/protocol";
import type { ManifestComponentSpec } from "@/a2ui/protocol";

export type A2uiTheme = Record<string, string | Record<string, string>> & {
  dark?: Record<string, string>;
};

export type A2uiEventSpec = {
  description?: string;
  parameters?: z.ZodTypeAny;
};

export type A2uiComponentDefinition = {
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  component: ComponentType<any> | ComponentType<never>;
  description?: string;
  props?: z.ZodTypeAny | Record<string, unknown>;
  manifest?: ManifestComponentSpec;
  events?: Record<string, A2uiEventSpec>;
  slots?: Record<string, "single" | "multiple">;
  writable?: readonly string[];
  parameterOrder?: string[];
};

export type A2uiCatalog = {
  id: string;
  components: Map<string, A2uiComponentDefinition>;
  manifestComponents: Record<string, ManifestComponentSpec>;
  functions: Record<string, unknown>;
  defs: Record<string, unknown>;
};

export type CreateA2uiCatalogOptions = {
  id: string;
  extends?: A2uiCatalog[];
  components?: Record<string, A2uiComponentDefinition>;
  overrides?: Record<string, Partial<A2uiComponentDefinition>>;
};

export type ExportA2uiCatalogMeta = {
  title?: string;
  description?: string;
  instructions?: string;
};

const DATA_BINDING_REF = { $ref: "common_types.json#/$defs/DataBinding" };
const FUNCTION_CALL_REF = { $ref: "common_types.json#/$defs/FunctionCall" };
const COMPONENT_ID_REF = { $ref: "common_types.json#/$defs/ComponentId" };
const CHILD_LIST_REF = { $ref: "common_types.json#/$defs/ChildList" };
const ACTION_REF = { $ref: "common_types.json#/$defs/Action" };

type JsonSchema = Record<string, unknown>;

function isZodSchema(v: unknown): v is z.ZodTypeAny {
  return (
    !!v &&
    typeof v === "object" &&
    "_def" in v &&
    typeof (v as z.ZodTypeAny)._def === "object"
  );
}

function wrapDynamic(
  inner: JsonSchema,
  description?: string,
): JsonSchema {
  if ("$ref" in inner) {
    return description ? { ...inner, description } : inner;
  }
  const out: JsonSchema = {};
  if (description) out.description = description;
  out.anyOf = [inner, DATA_BINDING_REF, FUNCTION_CALL_REF];
  return out;
}

function unwrapZod(t: z.ZodTypeAny): {
  inner: z.ZodTypeAny;
  optional: boolean;
  description?: string;
} {
  let cur = t;
  let optional = false;
  let description: string | undefined = t.description;
  while (
    cur._def &&
    ["ZodOptional", "ZodDefault", "ZodNullable", "ZodEffects"].includes(
      cur._def.typeName,
    )
  ) {
    if (cur._def.typeName !== "ZodEffects") optional = true;
    cur =
      cur._def.typeName === "ZodEffects" ? cur._def.schema : cur._def.innerType;
    if (!description && cur.description) description = cur.description;
  }
  return { inner: cur, optional, description };
}

function zodToJsonSchemaValue(t: z.ZodTypeAny): {
  schema: JsonSchema;
  slot?: "single" | "multiple";
  optional: boolean;
  description?: string;
} {
  const { inner, optional, description } = unwrapZod(t);
  const desc = description ?? inner.description;

  if (desc?.startsWith(A2UI_COMPONENT_ID_MARK)) {
    const cleanDesc = desc.slice(A2UI_COMPONENT_ID_MARK.length).trim();
    return {
      schema: cleanDesc
        ? { ...COMPONENT_ID_REF, description: cleanDesc }
        : { ...COMPONENT_ID_REF },
      slot: "single",
      optional,
      description: cleanDesc || undefined,
    };
  }
  if (desc?.startsWith(A2UI_CHILD_LIST_MARK)) {
    const cleanDesc = desc.slice(A2UI_CHILD_LIST_MARK.length).trim();
    return {
      schema: cleanDesc
        ? { ...CHILD_LIST_REF, description: cleanDesc }
        : { ...CHILD_LIST_REF },
      slot: "multiple",
      optional,
      description: cleanDesc || undefined,
    };
  }

  return {
    schema: wrapDynamic(zodInnerToJsonSchema(inner), desc),
    optional,
    description: desc,
  };
}

function zodInnerToJsonSchema(inner: z.ZodTypeAny): JsonSchema {
  const def = inner._def;
  switch (def.typeName) {
    case "ZodString":
      return { type: "string" };
    case "ZodNumber":
      return def.checks?.some((c: { kind?: string }) => c.kind === "int")
        ? { type: "integer" }
        : { type: "number" };
    case "ZodBoolean":
      return { type: "boolean" };
    case "ZodLiteral":
      return { const: def.value };
    case "ZodEnum":
      return { type: "string", enum: [...(def.values as string[])] };
    case "ZodNativeEnum": {
      const vals = Object.values(def.values as Record<string, string | number>);
      return { enum: vals };
    }
    case "ZodArray": {
      const item = zodToJsonSchemaValue(def.type);
      return {
        type: "array",
        items: item.schema,
      };
    }
    case "ZodRecord": {
      const valSchema = def.valueType
        ? zodToJsonSchemaValue(def.valueType).schema
        : {};
      return {
        type: "object",
        additionalProperties: valSchema,
      };
    }
    case "ZodObject": {
      const shape = def.shape() as Record<string, z.ZodTypeAny>;
      const properties: Record<string, JsonSchema> = {};
      const required: string[] = [];
      for (const [k, field] of Object.entries(shape)) {
        const res = zodToJsonSchemaValue(field);
        properties[k] = res.schema;
        if (!res.optional) required.push(k);
      }
      const out: JsonSchema = {
        type: "object",
        properties,
      };
      if (required.length) out.required = required;
      out.additionalProperties = def.unknownKeys === "passthrough";
      return out;
    }
    case "ZodUnion":
    case "ZodDiscriminatedUnion": {
      const options = (def.options as z.ZodTypeAny[]) ?? [];
      const optionSchemas = options.map((o) => {
        const u = unwrapZod(o);
        return zodInnerToJsonSchema(u.inner);
      });
      // Coalesce simple primitive union e.g. string | number -> { type: ["string", "number"] }
      const primitiveTypes = optionSchemas.every(
        (s) =>
          typeof s.type === "string" &&
          Object.keys(s).length === 1,
      );
      if (primitiveTypes) {
        return {
          type: optionSchemas.map((s) => s.type as string),
        };
      }
      return { anyOf: optionSchemas };
    }
    case "ZodAny":
    case "ZodUnknown":
    default:
      return {};
  }
}

function buildManifestSpecFromDef(
  name: string,
  def: A2uiComponentDefinition,
): ManifestComponentSpec {
  if (def.manifest) {
    return def.manifest;
  }

  const properties: Record<string, JsonSchema> = {};
  const required: string[] = [];
  const slots: Record<string, "single" | "multiple"> = {
    ...(def.slots ?? {}),
  };

  if (def.props && isZodSchema(def.props)) {
    const { inner } = unwrapZod(def.props);
    if (inner._def?.typeName === "ZodObject") {
      const shape = inner._def.shape() as Record<string, z.ZodTypeAny>;
      for (const [k, field] of Object.entries(shape)) {
        const res = zodToJsonSchemaValue(field);
        properties[k] = res.schema;
        if (res.slot) {
          slots[k] = res.slot;
        }
        if (!res.optional) {
          required.push(k);
        }
      }
    }
  } else if (def.props && typeof def.props === "object") {
    const rawProps = (def.props as { properties?: Record<string, JsonSchema> })
      .properties;
    if (rawProps) {
      Object.assign(properties, rawProps);
    }
    const rawReq = (def.props as { required?: string[] }).required;
    if (Array.isArray(rawReq)) {
      required.push(...rawReq);
    }
  }

  const events: Record<string, { description?: string }> = {};
  if (def.events) {
    for (const [evName, ev] of Object.entries(def.events)) {
      events[evName] = ev.description ? { description: ev.description } : {};
      properties[evName] = ev.description
        ? { ...ACTION_REF, description: ev.description }
        : { ...ACTION_REF };
    }
  }

  const spec: ManifestComponentSpec = {
    ...(def.description ? { description: def.description } : {}),
    props: {
      type: "object",
      properties,
      ...(required.length ? { required } : {}),
    },
    ...(Object.keys(slots).length ? { slots } : {}),
    ...(Object.keys(events).length ? { events } : {}),
    ...(def.writable?.length ? { writable: def.writable } : {}),
    ...(def.parameterOrder?.length ? { parameterOrder: def.parameterOrder } : {}),
  };

  // Validate unused name lint cleanly
  void name;
  return spec;
}

export function createA2uiCatalog(
  options: CreateA2uiCatalogOptions,
): A2uiCatalog {
  const components = new Map<string, A2uiComponentDefinition>();
  const manifestComponents: Record<string, ManifestComponentSpec> = {};
  const functions: Record<string, unknown> = {};
  const defs: Record<string, unknown> = {};

  for (const base of options.extends ?? []) {
    for (const [name, def] of base.components) {
      if (components.has(name)) {
        throw new Error(`Duplicate extended component "${name}" in catalog ${options.id}`);
      }
      components.set(name, def);
    }
    Object.assign(manifestComponents, base.manifestComponents);
    Object.assign(functions, base.functions);
    Object.assign(defs, base.defs);
  }

  for (const [name, def] of Object.entries(options.components ?? {})) {
    if (components.has(name)) {
      throw new Error(
        `Component "${name}" already exists in extended catalog; use overrides to replace it.`,
      );
    }
    components.set(name, def);
    manifestComponents[name] = buildManifestSpecFromDef(name, def);
  }

  for (const [name, patch] of Object.entries(options.overrides ?? {})) {
    const existing = components.get(name);
    if (!existing) {
      throw new Error(
        `Cannot override unknown component "${name}" in catalog ${options.id}`,
      );
    }
    components.set(name, {
      ...existing,
      ...patch,
    });
  }

  return {
    id: options.id,
    components,
    manifestComponents,
    functions,
    defs,
  };
}

function isPlainObj(v: unknown): v is JsonSchema {
  return !!v && typeof v === "object" && !Array.isArray(v);
}

function alreadyDynamicWrapped(raw: JsonSchema): boolean {
  if ("$ref" in raw) return true;
  if (!Array.isArray(raw.anyOf)) return false;
  return raw.anyOf.some(
    (b) =>
      isPlainObj(b) &&
      (b.$ref === DATA_BINDING_REF.$ref || b.$ref === FUNCTION_CALL_REF.$ref),
  );
}

function wrapManifestSchemaValue(raw: JsonSchema): JsonSchema {
  if (alreadyDynamicWrapped(raw)) {
    return raw;
  }
  const { description, ...rest } = raw;
  let inner: JsonSchema = rest;
  if (rest.type === "array" && isPlainObj(rest.items)) {
    inner = { ...rest, items: wrapManifestSchemaValue(rest.items) };
  } else if (
    rest.type === "object" &&
    isPlainObj(rest.properties) &&
    !("@path" in rest.properties) &&
    !("@call" in rest.properties)
  ) {
    const wrappedProps: Record<string, JsonSchema> = {};
    for (const [k, v] of Object.entries(rest.properties)) {
      wrappedProps[k] = isPlainObj(v) ? wrapManifestSchemaValue(v) : (v as JsonSchema);
    }
    inner = { ...rest, properties: wrappedProps };
  }
  return wrapDynamic(
    inner,
    typeof description === "string" ? description : undefined,
  );
}

export function exportA2uiCatalog(
  catalog: A2uiCatalog,
  meta: ExportA2uiCatalogMeta = {},
): {
  $schema: string;
  protocolVersion: string;
  catalogId: string;
  title?: string;
  description?: string;
  instructions?: string;
  components: Record<string, JsonSchema>;
  functions: Record<string, unknown>;
  $defs: Record<string, unknown>;
} {
  const exportedComponents: Record<string, JsonSchema> = {};
  for (const [name, spec] of Object.entries(catalog.manifestComponents)) {
    const hasRawManifest = Boolean(catalog.components.get(name)?.manifest);
    const rawProps = spec.props?.properties ?? {};
    const allProps: Record<string, JsonSchema> = {};

    for (const [key, val] of Object.entries(rawProps)) {
      allProps[key] =
        hasRawManifest && isPlainObj(val)
          ? wrapManifestSchemaValue(val)
          : (val as JsonSchema);
    }

    if (spec.slots) {
      for (const [slotName, slotKind] of Object.entries(spec.slots)) {
        if (!(slotName in allProps)) {
          allProps[slotName] =
            slotKind === "single"
              ? { ...COMPONENT_ID_REF }
              : { ...CHILD_LIST_REF };
        }
      }
    }

    if (spec.events) {
      for (const [evName, ev] of Object.entries(spec.events)) {
        if (!(evName in allProps)) {
          allProps[evName] = ev?.description
            ? { ...ACTION_REF, description: ev.description }
            : { ...ACTION_REF };
        }
      }
    }

    const orderedProps: Record<string, JsonSchema> = {
      component: { const: name },
    };
    for (const key of spec.parameterOrder ?? []) {
      if (key in allProps) {
        orderedProps[key] = allProps[key];
      }
    }
    for (const [key, val] of Object.entries(allProps)) {
      if (!(key in orderedProps)) {
        orderedProps[key] = val;
      }
    }

    const required = new Set(spec.props?.required ?? []);
    const orderedRequired = [
      "component",
      ...[...required].filter((r) => r !== "component"),
    ];
    exportedComponents[name] = {
      type: "object",
      ...(spec.description ? { description: spec.description } : {}),
      properties: orderedProps,
      required: orderedRequired,
    };
  }

  return {
    $schema: "https://json-schema.org/draft/2020-12/schema",
    protocolVersion: A2UI_VERSION,
    catalogId: catalog.id,
    ...(meta.title ? { title: meta.title } : {}),
    ...(meta.description ? { description: meta.description } : {}),
    ...(meta.instructions ? { instructions: meta.instructions } : {}),
    components: exportedComponents,
    functions: catalog.functions,
    $defs: {
      ...catalog.defs,
      anyComponent: {
        oneOf: Object.keys(exportedComponents).map((n) => ({
          $ref: `#/components/${n}`,
        })),
        discriminator: { propertyName: "component" },
      },
    },
  };
}
