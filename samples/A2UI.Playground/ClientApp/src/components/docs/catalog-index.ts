import { definitions } from "@/a2ui/catalog/definitions";
import type { ComponentName } from "@/a2ui/catalog/definitions";
import type { Category } from "@/a2ui/catalog/definitions/shared";
import { codeLensOwnDefinitions } from "@/a2ui/codelens/definitions";
import type { CodeLensOwnComponentName } from "@/a2ui/codelens/definitions";

/** Category order used by the sidebar, the overview and the command menu. */
export const CATEGORY_ORDER: Category[] = [
  "Layout",
  "Content",
  "Data display",
  "Charts",
  "Maps",
  "Inputs",
  "Feedback",
  "Domain",
];

export const CATEGORY_SLUG: Record<Category, string> = {
  Layout: "layout",
  Content: "content",
  "Data display": "data-display",
  Charts: "charts",
  Maps: "maps",
  Inputs: "inputs",
  Feedback: "feedback",
  Domain: "domain",
};

export const ALL_NAMES = Object.keys(definitions) as ComponentName[];
export const CODELENS_NAMES = Object.keys(
  codeLensOwnDefinitions,
) as CodeLensOwnComponentName[];

export type DocComponentName = ComponentName | CodeLensOwnComponentName;

export function namesIn(cat: Category): ComponentName[] {
  return ALL_NAMES.filter((n) => definitions[n].category === cat);
}

export const GROUPS = CATEGORY_ORDER.map((cat) => ({
  cat,
  items: namesIn(cat),
})).filter((g) => g.items.length);

/** Flat order (sidebar order) used for prev/next links. */
export const FLAT: DocComponentName[] = [
  ...GROUPS.flatMap((g) => g.items),
  ...CODELENS_NAMES,
];

export function isComponentName(n: string): n is ComponentName {
  return Object.prototype.hasOwnProperty.call(definitions, n);
}

export function isCodeLensComponentName(
  n: string,
): n is CodeLensOwnComponentName {
  return Object.prototype.hasOwnProperty.call(codeLensOwnDefinitions, n);
}
