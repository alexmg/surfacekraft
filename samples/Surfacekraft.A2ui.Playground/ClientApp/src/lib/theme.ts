"use client";

/**
 * Dark or light. The site defaults to Obsidian dark unless the visitor picked light with the header's
 * toggle, or the page was opened with `?theme=light`. Dark is the `dark` class on <html>, which is also
 * what switches the standard components to their theme's `dark` values.
 */
import { useSyncExternalStore } from "react";
import { THEME_KEY } from "./theme-script";

export type Theme = "light" | "dark";

const read = (): Theme =>
  document.documentElement.classList.contains("dark") ? "dark" : "light";

const subscribe = (fn: () => void) => {
  const mo = new MutationObserver(fn);
  mo.observe(document.documentElement, {
    attributes: true,
    attributeFilter: ["class"],
  });
  return () => mo.disconnect();
};

export const useTheme = (): Theme =>
  useSyncExternalStore(subscribe, read, () => "dark");

/** The toggle's pick, remembered for the next visit. A `?theme=` override is never stored. */
export function setTheme(theme: Theme) {
  const root = document.documentElement;
  root.classList.toggle("dark", theme === "dark");
  root.style.colorScheme = theme;
  try {
    localStorage.setItem(THEME_KEY, theme);
  } catch {
    // Storage blocked (for example, a private window): the pick lasts until the page reloads.
  }
}
