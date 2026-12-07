"use client";

import type { A2uiComponentDefinition } from "@/lib/a2ui-engine";
import { createStandardManifestCatalog, standardManifestComponents } from "./meta";
import { standardRenderers } from "./renderers";

const WRITABLE_PROPS: Record<string, readonly string[]> = {
  TextField: ["value"],
  TextArea: ["value"],
  Select: ["value"],
  CheckBox: ["value"],
  Radio: ["value"],
  RadioGroup: ["value"],
  Slider: ["value"],
  SegmentedControl: ["value"],
  ChoicePicker: ["value"],
  DateTimeInput: ["value"],
  Tabs: ["selectedIndex"],
  Carousel: ["activeIndex"],
  Popover: ["open"],
  Modal: ["open"],
  Map: ["selected"],
};

const overrides: Record<string, Partial<A2uiComponentDefinition>> = {};
for (const name of Object.keys(standardManifestComponents)) {
  const renderer = standardRenderers[name];
  const writable = WRITABLE_PROPS[name];
  if (renderer || writable) {
    overrides[name] = {
      ...(renderer ? { component: renderer } : {}),
      ...(writable ? { writable } : {}),
    };
  }
}

export const standardUI = createStandardManifestCatalog(overrides);
export { STANDARD_CATALOG_ID, standardManifestComponents } from "./meta";
export { standardRenderers } from "./renderers";
