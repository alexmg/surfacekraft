import { format as formatDateFns, isValid, parseISO } from "date-fns";
import { isCallBinding, isPathBinding } from "@/a2ui/protocol";

export type EvalContext = {
  dataModel: Record<string, unknown>;
  itemScope?: unknown;
  locals?: Record<string, unknown>;
};

function decodePointerToken(token: string): string {
  return token.replace(/~1/g, "/").replace(/~0/g, "~");
}

function splitPointer(path: string): string[] {
  if (!path || path === "/") return [];
  const trimmed = path.startsWith("/") ? path.slice(1) : path;
  if (!trimmed) return [];
  return trimmed.split("/").map(decodePointerToken);
}

/**
 * Resolves a JSON pointer against the root `dataModel`, or against `itemScope`
 * for relative paths inside a `ChildList` template (`{ componentId, path }`).
 */
export function getAt(
  dataModel: Record<string, unknown>,
  rawPath: string,
  itemScope?: unknown,
): unknown {
  if (rawPath === "" || rawPath === ".") {
    return itemScope !== undefined ? itemScope : dataModel;
  }
  if (!rawPath.startsWith("/") && itemScope !== undefined) {
    const rel = rawPath.startsWith("./") ? rawPath.slice(2) : rawPath;
    let cur: unknown = itemScope;
    for (const seg of splitPointer(rel)) {
      if (cur == null || typeof cur !== "object") return undefined;
      cur = (cur as Record<string, unknown>)[seg];
    }
    return cur;
  }
  let cur: unknown = dataModel;
  for (const seg of splitPointer(rawPath)) {
    if (cur == null || typeof cur !== "object") return undefined;
    cur = (cur as Record<string, unknown>)[seg];
  }
  return cur;
}

/** Immutably writes `value` at a JSON pointer path into `dataModel`. */
export function setAt(
  dataModel: Record<string, unknown>,
  rawPath: string,
  value: unknown,
): Record<string, unknown> {
  if (!rawPath || rawPath === "/") {
    return value && typeof value === "object" && !Array.isArray(value)
      ? { ...(value as Record<string, unknown>) }
      : dataModel;
  }
  const segs = splitPointer(rawPath);
  if (!segs.length) return dataModel;

  const write = (
    cur: unknown,
    idx: number,
  ): Record<string, unknown> | unknown[] => {
    const seg = segs[idx];
    const isLast = idx === segs.length - 1;
    if (Array.isArray(cur)) {
      const next = [...cur];
      const num = Number(seg);
      if (Number.isInteger(num) && num >= 0) {
        next[num] = isLast ? value : write(cur[num], idx + 1);
      }
      return next;
    }
    const base =
      cur && typeof cur === "object"
        ? { ...(cur as Record<string, unknown>) }
        : {};
    base[seg] = isLast ? value : write(base[seg], idx + 1);
    return base;
  };

  return write(dataModel, 0) as Record<string, unknown>;
}

/** Safe recursive-descent arithmetic/comparison/logical/ternary evaluator (no eval/Function). */
export function evaluateExpression(
  expression: string,
  vars: Record<string, unknown>,
): unknown {
  const src = expression.trim();
  if (!src) return "";
  let i = 0;

  const ws = () => {
    while (i < src.length && /\s/.test(src[i])) i++;
  };

  const peek = (s: string) => {
    ws();
    return src.startsWith(s, i);
  };

  const consume = (s: string) => {
    if (!peek(s)) return false;
    i += s.length;
    return true;
  };

  const readIdent = (): string | null => {
    ws();
    const m = /^[A-Za-z_$][A-Za-z0-9_$]*/.exec(src.slice(i));
    if (!m) return null;
    i += m[0].length;
    return m[0];
  };

  const funcs: Record<string, (...a: number[]) => number> = {
    min: (...a) => Math.min(...a),
    max: (...a) => Math.max(...a),
    round: (x, d = 0) => {
      const f = Math.pow(10, d);
      return Math.round(x * f) / f;
    },
    floor: (x) => Math.floor(x),
    ceil: (x) => Math.ceil(x),
    abs: (x) => Math.abs(x),
    pow: (x, y) => Math.pow(x, y),
    sqrt: (x) => Math.sqrt(x),
    exp: (x) => Math.exp(x),
    ln: (x) => Math.log(x),
    log: (x) => Math.log(x),
    log10: (x) => Math.log10(x),
  };

  const parseTernary = (): unknown => {
    const cond = parseOr();
    if (consume("?")) {
      const a = parseTernary();
      consume(":");
      const b = parseTernary();
      return cond ? a : b;
    }
    return cond;
  };

  const parseOr = (): unknown => {
    let left = parseAnd();
    while (consume("||")) {
      const right = parseAnd();
      left = Boolean(left) || Boolean(right);
    }
    return left;
  };

  const parseAnd = (): unknown => {
    let left = parseEq();
    while (consume("&&")) {
      const right = parseEq();
      left = Boolean(left) && Boolean(right);
    }
    return left;
  };

  const parseEq = (): unknown => {
    let left = parseRel();
    for (;;) {
      if (consume("===")) left = left === parseRel();
      else if (consume("!==")) left = left !== parseRel();
      else if (consume("==")) left = left == parseRel();
      else if (consume("!=")) left = left != parseRel();
      else break;
    }
    return left;
  };

  const parseRel = (): unknown => {
    let left = parseAdd();
    for (;;) {
      if (consume("<=")) left = Number(left) <= Number(parseAdd());
      else if (consume(">=")) left = Number(left) >= Number(parseAdd());
      else if (consume("<")) left = Number(left) < Number(parseAdd());
      else if (consume(">")) left = Number(left) > Number(parseAdd());
      else break;
    }
    return left;
  };

  const parseAdd = (): unknown => {
    let left = parseMul();
    for (;;) {
      if (consume("+")) {
        const right = parseMul();
        left =
          typeof left === "string" || typeof right === "string"
            ? `${left ?? ""}${right ?? ""}`
            : Number(left) + Number(right);
      } else if (consume("-")) {
        left = Number(left) - Number(parseMul());
      } else {
        break;
      }
    }
    return left;
  };

  const parseMul = (): unknown => {
    let left = parsePow();
    for (;;) {
      if (consume("*")) left = Number(left) * Number(parsePow());
      else if (consume("/")) {
        const r = Number(parsePow());
        left = r === 0 ? 0 : Number(left) / r;
      } else if (consume("%")) {
        const r = Number(parsePow());
        left = r === 0 ? 0 : Number(left) % r;
      } else {
        break;
      }
    }
    return left;
  };

  const parsePow = (): unknown => {
    const left = parseUnary();
    if (consume("^") || consume("**")) {
      return Math.pow(Number(left), Number(parsePow()));
    }
    return left;
  };

  const parseUnary = (): unknown => {
    if (consume("!")) return !parseUnary();
    if (consume("-")) return -Number(parseUnary());
    if (consume("+")) return Number(parseUnary());
    return parsePrimary();
  };

  const parsePrimary = (): unknown => {
    ws();
    if (consume("(")) {
      const inner = parseTernary();
      consume(")");
      return inner;
    }
    const ch = src[i];
    if (ch === '"' || ch === "'") {
      const quote = ch;
      i++;
      let s = "";
      while (i < src.length && src[i] !== quote) {
        if (src[i] === "\\" && i + 1 < src.length) {
          s += src[i + 1];
          i += 2;
        } else {
          s += src[i++];
        }
      }
      if (src[i] === quote) i++;
      return s;
    }
    const numMatch = /^(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?/.exec(
      src.slice(i),
    );
    if (numMatch) {
      i += numMatch[0].length;
      return Number(numMatch[0]);
    }
    const ident = readIdent();
    if (ident !== null) {
      if (ident === "true") return true;
      if (ident === "false") return false;
      if (ident === "null") return null;
      if (ident === "pi" || ident === "PI") return Math.PI;
      if (ident === "e" || ident === "E") return Math.E;
      if (consume("(")) {
        const args: number[] = [];
        if (!consume(")")) {
          do {
            args.push(Number(parseTernary()));
          } while (consume(","));
          consume(")");
        }
        const fn = funcs[ident];
        return fn ? fn(...args) : 0;
      }
      let val: unknown = vars[ident];
      while (consume(".")) {
        const prop = readIdent();
        if (prop && val && typeof val === "object") {
          val = (val as Record<string, unknown>)[prop];
        } else {
          val = undefined;
        }
      }
      return val;
    }
    return undefined;
  };

  try {
    return parseTernary();
  } catch {
    return undefined;
  }
}

function interpolateTemplate(
  template: string,
  ctx: EvalContext,
  preserveSingleType = false,
): unknown {
  const wholeMatch = /^\$\{([^}]+)\}$/.exec(template.trim());
  const resolveExpr = (expr: string): unknown => {
    const trimmed = expr.trim();
    if (trimmed.startsWith("/")) {
      return getAt(ctx.dataModel, trimmed, ctx.itemScope);
    }
    const vars: Record<string, unknown> = {
      ...(ctx.dataModel ?? {}),
      ...(ctx.itemScope && typeof ctx.itemScope === "object"
        ? (ctx.itemScope as Record<string, unknown>)
        : {}),
      ...(ctx.locals ?? {}),
    };
    const evaluated = evaluateExpression(trimmed, vars);
    if (evaluated !== undefined) return evaluated;
    return getAt(ctx.dataModel, trimmed, ctx.itemScope);
  };

  if (preserveSingleType && wholeMatch && template.trim() === template) {
    return resolveExpr(wholeMatch[1]);
  }

  return template.replace(/\$\{([^}]+)\}/g, (_, inner: string) => {
    const val = resolveExpr(inner);
    return val == null ? "" : String(val);
  });
}

function expandSeriesItem(item: unknown, ctx: EvalContext): unknown {
  if (typeof item === "string") {
    return item.includes("${") ? interpolateTemplate(item, ctx, true) : item;
  }
  if (Array.isArray(item)) {
    return item.map((x) => expandSeriesItem(x, ctx));
  }
  if (item && typeof item === "object") {
    if (isPathBinding(item) || isCallBinding(item)) {
      return resolveDynamicValue(item, ctx);
    }
    const out: Record<string, unknown> = {};
    for (const [k, v] of Object.entries(item)) {
      out[k] = expandSeriesItem(v, ctx);
    }
    return out;
  }
  return item;
}

export function evalFunctionCall(
  call: { "@call": string; args?: Record<string, unknown> },
  ctx: EvalContext,
): unknown {
  const name = call["@call"];
  const rawArgs = call.args ?? {};

  // `series` keeps raw `item` template until the loop runs
  if (name === "series") {
    const count = Math.max(
      0,
      Math.min(200, Number(resolveDynamicValue(rawArgs.count, ctx)) || 0),
    );
    const start =
      rawArgs.start !== undefined
        ? Number(resolveDynamicValue(rawArgs.start, ctx)) || 0
        : 1;
    const variable =
      typeof rawArgs.variable === "string" && rawArgs.variable
        ? rawArgs.variable
        : "i";
    const extraLocals: Record<string, unknown> = { ...(ctx.locals ?? {}) };
    for (const [k, v] of Object.entries(rawArgs)) {
      if (k === "count" || k === "item" || k === "variable" || k === "start") {
        continue;
      }
      extraLocals[k] = resolveDynamicValue(v, ctx);
    }
    const out: unknown[] = [];
    for (let idx = 0; idx < count; idx++) {
      const loopVal = start + idx;
      out.push(
        expandSeriesItem(rawArgs.item, {
          ...ctx,
          locals: { ...extraLocals, [variable]: loopVal },
        }),
      );
    }
    return out;
  }

  const args: Record<string, unknown> = {};
  for (const [k, v] of Object.entries(rawArgs)) {
    args[k] = resolveDynamicValue(v, ctx);
  }

  switch (name) {
    case "required": {
      const v = args.value;
      if (v === null || v === undefined) return false;
      if (typeof v === "string") return v.trim().length > 0;
      if (Array.isArray(v)) return v.length > 0;
      if (typeof v === "boolean") return v;
      return true;
    }
    case "regex": {
      const v = String(args.value ?? "");
      const pattern = String(args.pattern ?? "");
      try {
        return new RegExp(pattern).test(v);
      } catch {
        return false;
      }
    }
    case "length": {
      const v = args.value;
      const len =
        typeof v === "string" || Array.isArray(v)
          ? v.length
          : String(v ?? "").length;
      if (args.min !== undefined && len < Number(args.min)) return false;
      if (args.max !== undefined && len > Number(args.max)) return false;
      return true;
    }
    case "numeric": {
      const num =
        typeof args.value === "number" ? args.value : Number(args.value);
      if (!Number.isFinite(num)) return false;
      if (args.min !== undefined && num < Number(args.min)) return false;
      if (args.max !== undefined && num > Number(args.max)) return false;
      return true;
    }
    case "email": {
      const v = String(args.value ?? "").trim();
      return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(v);
    }
    case "formatString": {
      const template = String(args.value ?? "");
      return String(interpolateTemplate(template, ctx, false));
    }
    case "formatNumber": {
      const num = Number(args.value);
      if (!Number.isFinite(num)) return String(args.value ?? "");
      const decimals =
        args.decimals !== undefined ? Number(args.decimals) : undefined;
      return new Intl.NumberFormat("en-US", {
        useGrouping: args.grouping !== false,
        ...(decimals !== undefined
          ? { minimumFractionDigits: decimals, maximumFractionDigits: decimals }
          : { maximumFractionDigits: 2 }),
      }).format(num);
    }
    case "formatCurrency": {
      const num = Number(args.value);
      if (!Number.isFinite(num)) return String(args.value ?? "");
      const currency =
        typeof args.currency === "string" && args.currency
          ? args.currency
          : "USD";
      const decimals =
        args.decimals !== undefined ? Number(args.decimals) : 2;
      return new Intl.NumberFormat("en-US", {
        style: "currency",
        currency,
        useGrouping: args.grouping !== false,
        minimumFractionDigits: decimals,
        maximumFractionDigits: decimals,
      }).format(num);
    }
    case "formatDate": {
      const raw = args.value;
      const fmt = typeof args.format === "string" ? args.format : "MMM d, yyyy";
      let d: Date | null = null;
      if (typeof raw === "number") d = new Date(raw);
      else if (typeof raw === "string") {
        const parsed = parseISO(raw);
        d = isValid(parsed) ? parsed : new Date(raw);
      }
      if (!d || !isValid(d)) return String(raw ?? "");
      try {
        return formatDateFns(d, fmt);
      } catch {
        return d.toLocaleDateString();
      }
    }
    case "pluralize": {
      const num = Number(args.value) || 0;
      if (num === 0 && typeof args.zero === "string") return args.zero;
      const rule = new Intl.PluralRules("en-US").select(num);
      return String(args[rule] ?? args.other ?? "");
    }
    case "openUrl": {
      const rawUrl = String(args.url ?? "").trim();
      if (/^https?:\/\//i.test(rawUrl) && typeof window !== "undefined") {
        window.open(rawUrl, "_blank", "noopener,noreferrer");
      }
      return undefined;
    }
    case "and": {
      const vals = Array.isArray(args.values) ? args.values : [];
      return vals.every(Boolean);
    }
    case "or": {
      const vals = Array.isArray(args.values) ? args.values : [];
      return vals.some(Boolean);
    }
    case "not":
      return !args.value;
    case "calc": {
      const expr = String(args.expression ?? "");
      const vars: Record<string, unknown> = {
        ...(ctx.dataModel ?? {}),
        ...(ctx.locals ?? {}),
      };
      for (const [k, v] of Object.entries(args)) {
        if (k !== "expression") vars[k] = v;
      }
      return evaluateExpression(expr, vars);
    }
    default:
      return undefined;
  }
}

export function resolveDynamicValue(value: unknown, ctx: EvalContext): unknown {
  if (isPathBinding(value)) {
    return getAt(ctx.dataModel, value["@path"], ctx.itemScope);
  }
  if (isCallBinding(value)) {
    return evalFunctionCall(value, ctx);
  }
  if (Array.isArray(value)) {
    return value.map((item) => resolveDynamicValue(item, ctx));
  }
  if (value && typeof value === "object") {
    const out: Record<string, unknown> = {};
    for (const [k, v] of Object.entries(value)) {
      out[k] = resolveDynamicValue(v, ctx);
    }
    return out;
  }
  return value;
}
