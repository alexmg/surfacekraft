"use client";

import type { ComponentType } from "react";
import { dataMediaStandardRenderers } from "./data-media-renderers";
import { inputStandardRenderers } from "./input-renderers";
import { layoutStandardRenderers } from "./layout-renderers";
import { textStandardRenderers } from "./text-renderers";

export const standardRenderers: Record<
  string,
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  ComponentType<any>
> = {
  ...layoutStandardRenderers,
  ...textStandardRenderers,
  ...inputStandardRenderers,
  ...dataMediaStandardRenderers,
};
