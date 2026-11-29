type LegacyCommandDocument = {
  execCommand?: (commandId: string, showUI?: boolean, value?: string) => boolean;
};

/**
 * Invokes `document.execCommand` without tripping TypeScript's `@deprecated` overload.
 * Needed where no standard replacement exists: `<textarea>` edits that preserve native
 * undo/redo (`insertText`), and clipboard copy fallback on non-HTTPS origins (`copy`).
 */
export function execLegacyCommand(commandId: "insertText" | "copy", value?: string): boolean {
  try {
    const fn = (document as unknown as LegacyCommandDocument).execCommand;
    return typeof fn === "function" ? fn.call(document, commandId, false, value) : false;
  } catch {
    return false;
  }
}
