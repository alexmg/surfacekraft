const INDENT = "  ";
const MAX_FORMAT_LENGTH = 150_000;

const HTML_VOID_TAGS = new Set([
  "area",
  "base",
  "br",
  "col",
  "embed",
  "hr",
  "img",
  "input",
  "link",
  "meta",
  "param",
  "source",
  "track",
  "wbr",
]);

const HTML_PRESERVE_TAGS = new Set(["pre", "textarea"]);
const HTML_RAW_CODE_TAGS = new Set(["script", "style"]);

const JS_REGEX_PRECEDING_KEYWORDS = new Set([
  "return",
  "throw",
  "case",
  "in",
  "of",
  "typeof",
  "void",
  "delete",
  "new",
  "else",
  "yield",
  "await",
  "instanceof",
  "do",
]);

function pad(depth: number): string {
  return depth > 0 ? INDENT.repeat(depth) : "";
}

function indentBlock(text: string, depth: number): string {
  const prefix = pad(depth);
  return text
    .split("\n")
    .map((line) => (line.length > 0 ? prefix + line : ""))
    .join("\n");
}

function skipWhitespace(src: string, start: number): number {
  let i = start;
  while (i < src.length && /\s/.test(src[i])) i++;
  return i;
}

function isCssDeclarationColon(src: string, pos: number): boolean {
  let inStr: string | null = null;
  let inComment = false;
  let parenDepth = 0;
  for (let i = pos + 1; i < src.length; i++) {
    const ch = src[i];
    if (inComment) {
      if (ch === "*" && src[i + 1] === "/") {
        inComment = false;
        i++;
      }
      continue;
    }
    if (inStr) {
      if (ch === "\\") {
        i++;
      } else if (ch === inStr) {
        inStr = null;
      }
      continue;
    }
    if (ch === "/" && src[i + 1] === "*") {
      inComment = true;
      i++;
      continue;
    }
    if (ch === '"' || ch === "'") {
      inStr = ch;
      continue;
    }
    if (ch === "(") parenDepth++;
    else if (ch === ")" && parenDepth > 0) parenDepth--;
    else if (parenDepth === 0) {
      if (ch === ";") return true;
      if (ch === "{") return false;
      if (ch === "}") return true;
    }
  }
  return true;
}

/**
 * Formats minified or single-line CSS with 2-space indentation while preserving
 * strings, comments, selectors, and parenthesized expressions.
 */
export function formatCss(input: string): string {
  if (!input || input.length > MAX_FORMAT_LENGTH) return input;
  const src = input.trim();
  if (!src) return "";

  const lines: string[] = [];
  let line = "";
  let depth = 0;
  let parenDepth = 0;

  const pushLine = () => {
    const trimmed = line.trim();
    if (trimmed) {
      lines.push(pad(depth) + trimmed);
    }
    line = "";
  };

  for (let i = 0; i < src.length; i++) {
    const ch = src[i];

    // Comments
    if (ch === "/" && src[i + 1] === "*") {
      const end = src.indexOf("*/", i + 2);
      const comment = end === -1 ? src.slice(i) : src.slice(i, end + 2);
      if (line.trim()) pushLine();
      lines.push(indentBlock(comment, depth));
      i = end === -1 ? src.length : end + 1;
      continue;
    }

    // Strings
    if (ch === '"' || ch === "'") {
      let j = i + 1;
      while (j < src.length) {
        if (src[j] === "\\") j += 2;
        else if (src[j] === ch) {
          j++;
          break;
        } else j++;
      }
      line += src.slice(i, j);
      i = j - 1;
      continue;
    }

    if (ch === "(") {
      parenDepth++;
      line += ch;
      continue;
    }
    if (ch === ")") {
      if (parenDepth > 0) parenDepth--;
      line += ch;
      continue;
    }

    if (ch === "{") {
      const trimmed = line.trim();
      lines.push(pad(depth) + (trimmed ? `${trimmed} {` : "{"));
      line = "";
      depth++;
      continue;
    }

    if (ch === "}") {
      pushLine();
      if (depth > 0) depth--;
      lines.push(pad(depth) + "}");
      // Add a blank line between top-level blocks when more content follows.
      const next = skipWhitespace(src, i + 1);
      if (depth === 0 && next < src.length && src[next] !== "}") {
        lines.push("");
      }
      continue;
    }

    if (ch === ";" && parenDepth === 0) {
      line += ";";
      pushLine();
      continue;
    }

    if (ch === ":" && parenDepth === 0 && depth > 0) {
      const next = src[i + 1];
      const prev = src[i - 1];
      if (
        next !== undefined &&
        next !== ":" &&
        prev !== ":" &&
        !/\s/.test(next) &&
        isCssDeclarationColon(src, i)
      ) {
        line += ": ";
        continue;
      }
    }

    if (/\s/.test(ch)) {
      if (line.length > 0 && !line.endsWith(" ")) {
        line += " ";
      }
      continue;
    }

    line += ch;
  }

  pushLine();
  return lines.join("\n").replace(/\n{3,}/g, "\n\n").trimEnd();
}

function canStartRegex(prevChar: string, prevWord: string): boolean {
  if (JS_REGEX_PRECEDING_KEYWORDS.has(prevWord)) return true;
  if (!prevChar) return true;
  return "([{,;:!&=|?+-*%~^<>".includes(prevChar);
}

function readNextWord(src: string, start: number): string {
  const i = skipWhitespace(src, start);
  let j = i;
  while (j < src.length && /[A-Za-z0-9_$]/.test(src[j])) j++;
  return src.slice(i, j);
}

function readQuotedLiteral(src: string, start: number, quote: string): number {
  let i = start + 1;
  while (i < src.length) {
    if (src[i] === "\\") {
      i += 2;
      continue;
    }
    if (src[i] === quote) return i + 1;
    i++;
  }
  return src.length;
}

function readRegexLiteral(src: string, start: number): number {
  let i = start + 1;
  let inClass = false;
  while (i < src.length) {
    const ch = src[i];
    if (ch === "\\") {
      i += 2;
      continue;
    }
    if (ch === "[") inClass = true;
    else if (ch === "]") inClass = false;
    else if (ch === "/" && !inClass) {
      i++;
      while (i < src.length && /[a-z]/i.test(src[i])) i++;
      return i;
    } else if (ch === "\n") {
      return start + 1;
    }
    i++;
  }
  return src.length;
}

/**
 * Formats minified or single-line JavaScript with 2-space indentation while
 * preserving strings, template literals, regex literals, comments, and `for(...)` headers.
 */
export function formatJs(input: string): string {
  if (!input || input.length > MAX_FORMAT_LENGTH) return input;
  const src = input.trim();
  if (!src) return "";

  const lines: string[] = [];
  let line = "";
  let depth = 0;
  let parenDepth = 0;
  let prevChar = "";
  let currentWord = "";

  const pushLine = () => {
    const trimmed = line.trimEnd();
    if (trimmed.trim()) {
      lines.push(pad(depth) + trimmed.trimStart());
    }
    line = "";
  };

  const trackTokenChar = (ch: string) => {
    if (/[A-Za-z0-9_$]/.test(ch)) {
      currentWord += ch;
    } else if (!/\s/.test(ch)) {
      currentWord = "";
    }
    if (!/\s/.test(ch)) prevChar = ch;
  };

  for (let i = 0; i < src.length; i++) {
    const ch = src[i];
    const next = src[i + 1];

    // Line comment
    if (ch === "/" && next === "/") {
      const end = src.indexOf("\n", i + 2);
      const comment = end === -1 ? src.slice(i) : src.slice(i, end);
      line += comment.trimEnd();
      pushLine();
      i = end === -1 ? src.length : end;
      currentWord = "";
      continue;
    }

    // Block comment
    if (ch === "/" && next === "*") {
      const end = src.indexOf("*/", i + 2);
      const comment = end === -1 ? src.slice(i) : src.slice(i, end + 2);
      if (comment.includes("\n")) {
        if (line.trim()) pushLine();
        lines.push(indentBlock(comment, depth));
      } else {
        line += comment;
      }
      i = end === -1 ? src.length : end + 1;
      currentWord = "";
      continue;
    }

    // Strings & template literals (preserved verbatim)
    if (ch === '"' || ch === "'" || ch === "`") {
      const end = readQuotedLiteral(src, i, ch);
      line += src.slice(i, end);
      i = end - 1;
      prevChar = ch;
      currentWord = "";
      continue;
    }

    // Regex literal
    if (ch === "/" && canStartRegex(prevChar, currentWord)) {
      const end = readRegexLiteral(src, i);
      if (end > i + 1) {
        line += src.slice(i, end);
        i = end - 1;
        prevChar = "/";
        currentWord = "";
        continue;
      }
    }

    if (ch === "(") {
      parenDepth++;
      line += ch;
      trackTokenChar(ch);
      continue;
    }
    if (ch === ")") {
      if (parenDepth > 0) parenDepth--;
      line += ch;
      trackTokenChar(ch);
      continue;
    }

    if (ch === "{") {
      const nextNonWs = skipWhitespace(src, i + 1);
      // Keep empty blocks / empty object literals compact on a single line.
      if (src[nextNonWs] === "}") {
        line += "{}";
        i = nextNonWs;
        prevChar = "}";
        currentWord = "";
        continue;
      }
      const trimmed = line.trimEnd();
      if (trimmed && !trimmed.endsWith(" ") && !trimmed.endsWith("(") && !trimmed.endsWith("[")) {
        line = trimmed + " {";
      } else {
        line = trimmed + "{";
      }
      pushLine();
      depth++;
      prevChar = "{";
      currentWord = "";
      continue;
    }

    if (ch === "}") {
      pushLine();
      if (depth > 0) depth--;
      line = "}";
      prevChar = "}";
      currentWord = "";
      const nextNonWs = skipWhitespace(src, i + 1);
      const nextChar = src[nextNonWs];
      const nextWord = readNextWord(src, nextNonWs);
      if (
        nextWord === "else" ||
        nextWord === "catch" ||
        nextWord === "finally" ||
        nextWord === "while"
      ) {
        line += " ";
        i = nextNonWs - 1;
      } else if (
        nextChar === "," ||
        nextChar === ";" ||
        nextChar === ")" ||
        nextChar === "]" ||
        nextChar === "."
      ) {
        i = nextNonWs - 1;
      } else if (nextNonWs < src.length) {
        pushLine();
        i = nextNonWs - 1;
      }
      continue;
    }

    if (ch === ";" && parenDepth === 0) {
      line += ";";
      prevChar = ";";
      currentWord = "";
      const nextNonWs = skipWhitespace(src, i + 1);
      // Keep trailing inline line comments on the same line as the statement.
      if (src[nextNonWs] === "/" && src[nextNonWs + 1] === "/") {
        line += " ";
        i = nextNonWs - 1;
      } else {
        pushLine();
        if (nextNonWs < src.length) i = nextNonWs - 1;
      }
      continue;
    }

    if (ch === "\n" || ch === "\r") {
      if (line.trim()) pushLine();
      currentWord = "";
      continue;
    }

    if (/\s/.test(ch)) {
      if (line.length > 0 && !line.endsWith(" ")) {
        line += " ";
      }
      currentWord = "";
      continue;
    }

    line += ch;
    trackTokenChar(ch);
  }

  pushLine();
  return lines.join("\n").trimEnd();
}

/** Finds the closing `>` index of an HTML tag, ignoring `>` inside quoted attribute values. */
function findTagEnd(src: string, start: number): number {
  let quote: string | null = null;
  for (let i = start + 1; i < src.length; i++) {
    const ch = src[i];
    if (quote) {
      if (ch === quote) quote = null;
    } else if (ch === '"' || ch === "'") {
      quote = ch;
    } else if (ch === ">") {
      return i;
    }
  }
  return -1;
}

function getTagName(tag: string): string {
  const m = tag.match(/^<\/?\s*([A-Za-z][A-Za-z0-9:_-]*)/);
  return m ? m[1].toLowerCase() : "";
}

function isJsonScriptTag(openTag: string): boolean {
  const m = openTag.match(/\btype\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s>]+))/i);
  if (!m) return false;
  const type = (m[1] ?? m[2] ?? m[3] ?? "").toLowerCase();
  return type === "importmap" || type.endsWith("json");
}

function formatEmbeddedCode(tagName: string, openTag: string, body: string): string {
  const trimmed = body.trim();
  if (!trimmed) return "";
  if (tagName === "style") return formatCss(trimmed);
  if (isJsonScriptTag(openTag)) {
    try {
      return JSON.stringify(JSON.parse(trimmed), null, 2);
    } catch {
      return trimmed;
    }
  }
  return formatJs(trimmed);
}

/**
 * Formats minified or single-line HTML with 2-space indentation, recursively
 * formatting embedded `<style>` and `<script>` blocks and preserving `<pre>`/`<textarea>`.
 */
export function formatHtml(input: string): string {
  if (!input || input.length > MAX_FORMAT_LENGTH) return input;
  const src = input.trim();
  if (!src) return "";

  const lines: string[] = [];
  let depth = 0;
  let i = 0;

  while (i < src.length) {
    if (src[i] !== "<") {
      const nextTag = src.indexOf("<", i);
      const rawText = nextTag === -1 ? src.slice(i) : src.slice(i, nextTag);
      const text = rawText.trim();
      if (text) {
        lines.push(indentBlock(text, depth));
      }
      i = nextTag === -1 ? src.length : nextTag;
      continue;
    }

    // HTML comment
    if (src.startsWith("<!--", i)) {
      const end = src.indexOf("-->", i + 4);
      const comment = end === -1 ? src.slice(i) : src.slice(i, end + 3);
      lines.push(indentBlock(comment, depth));
      i = end === -1 ? src.length : end + 3;
      continue;
    }

    const tagEnd = findTagEnd(src, i);
    if (tagEnd === -1) {
      // Unclosed trailing tag during streaming; emit verbatim.
      lines.push(pad(depth) + src.slice(i));
      break;
    }

    const tag = src.slice(i, tagEnd + 1);
    i = tagEnd + 1;

    // Declarations such as <!doctype html>
    if (tag.startsWith("<!") || tag.startsWith("<?")) {
      lines.push(pad(depth) + tag);
      continue;
    }

    const isClose = tag.startsWith("</");
    const tagName = getTagName(tag);
    const isSelfClosing = tag.endsWith("/>") || HTML_VOID_TAGS.has(tagName);

    if (isClose) {
      if (depth > 0) depth--;
      lines.push(pad(depth) + tag);
      continue;
    }

    // Raw embedded code tags (<script>, <style>)
    if (!isSelfClosing && HTML_RAW_CODE_TAGS.has(tagName)) {
      const closeRe = new RegExp(`</${tagName}\\s*>`, "i");
      const rest = src.slice(i);
      const closeMatch = closeRe.exec(rest);
      if (closeMatch) {
        const inner = rest.slice(0, closeMatch.index);
        const closeTag = closeMatch[0];
        const formattedInner = formatEmbeddedCode(tagName, tag, inner);
        if (!formattedInner) {
          lines.push(pad(depth) + tag + closeTag);
        } else if (!formattedInner.includes("\n") && tag.length + formattedInner.length + closeTag.length <= 80) {
          lines.push(pad(depth) + `${tag}${formattedInner}${closeTag}`);
        } else {
          lines.push(pad(depth) + tag);
          lines.push(indentBlock(formattedInner, depth + 1));
          lines.push(pad(depth) + closeTag);
        }
        i += closeMatch.index + closeTag.length;
        continue;
      }
      // Streaming incomplete <script>/<style>
      lines.push(pad(depth) + tag);
      const formattedPartial = formatEmbeddedCode(tagName, tag, rest);
      if (formattedPartial) {
        lines.push(indentBlock(formattedPartial, depth + 1));
      }
      break;
    }

    // Whitespace-sensitive tags (<pre>, <textarea>)
    if (!isSelfClosing && HTML_PRESERVE_TAGS.has(tagName)) {
      const closeRe = new RegExp(`</${tagName}\\s*>`, "i");
      const rest = src.slice(i);
      const closeMatch = closeRe.exec(rest);
      if (closeMatch) {
        const inner = rest.slice(0, closeMatch.index);
        lines.push(pad(depth) + tag + inner + closeMatch[0]);
        i += closeMatch.index + closeMatch[0].length;
        continue;
      }
      lines.push(pad(depth) + tag + rest);
      break;
    }

    // Keep short text-only elements (e.g. <title>App</title>, <button>Go</button>) on one line.
    if (!isSelfClosing && tagName) {
      const nextLt = src.indexOf("<", i);
      if (nextLt !== -1) {
        const textBetween = src.slice(i, nextLt);
        const closeTagEnd = findTagEnd(src, nextLt);
        if (closeTagEnd !== -1 && !textBetween.includes("\n")) {
          const maybeClose = src.slice(nextLt, closeTagEnd + 1);
          if (maybeClose.startsWith("</") && getTagName(maybeClose) === tagName) {
            const combinedLen = tag.length + textBetween.length + maybeClose.length;
            if (combinedLen <= 80) {
              lines.push(pad(depth) + tag + textBetween + maybeClose);
              i = closeTagEnd + 1;
              continue;
            }
          }
        }
      }
    }

    lines.push(pad(depth) + tag);
    if (!isSelfClosing && tagName) {
      depth++;
    }
  }

  return lines.join("\n").trimEnd();
}
