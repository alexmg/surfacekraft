"use client";

import { useId, useState } from "react";
import type { CSSProperties, MouseEvent, ReactNode } from "react";
import { Check, Search, X } from "lucide-react";
import { iconFor } from "@/a2ui/catalog/renderers/data";
import { useBound } from "@/a2ui/catalog/renderers/use-bound";
import { Checkbox } from "@/components/ui/checkbox";
import { RadioGroup, RadioGroupItem } from "@/components/ui/radio-group";
import {
  Select as UiSelect,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Slider as UiSlider } from "@/components/ui/slider";
import { cn } from "@/lib/utils";
import { useA2uiAccessibility } from "@/lib/a2ui-engine";
import {
  containerStyle,
  evaluateChecks,
  normalizeOptions,
  num,
  str,
} from "./style-utils";

type P = Record<string, unknown>;

function FieldShell({
  id,
  label,
  required,
  right,
  check,
  children,
  weight,
}: {
  id: string;
  label?: string;
  required?: boolean;
  right?: ReactNode;
  check?: { message: string; severity: "error" | "warning"; blocks: boolean };
  children: ReactNode;
  weight?: number;
}) {
  return (
    <div
      className="flex w-full min-w-0 flex-col gap-1.5"
      style={{ flexGrow: weight }}
    >
      {label || right ? (
        <div className="flex min-w-0 items-baseline justify-between gap-2">
          {label ? (
            <label
              htmlFor={id}
              className="truncate text-[12.5px] font-medium"
              style={{ color: "var(--a2ui-color-text-default, currentColor)" }}
            >
              {label}
              {required ? (
                <span
                  className="ml-0.5"
                  style={{ color: "var(--a2ui-color-text-danger, #e11d48)" }}
                >
                  *
                </span>
              ) : null}
            </label>
          ) : (
            <span />
          )}
          {right}
        </div>
      ) : null}
      {children}
      {check ? (
        <p
          className="m-0 text-[11.5px]"
          style={{
            color:
              check.severity === "warning"
                ? "var(--a2ui-color-text-warning, #d97706)"
                : "var(--a2ui-color-text-danger, #e11d48)",
          }}
        >
          {check.message}
        </p>
      ) : null}
    </div>
  );
}

const inputBaseStyle = (invalid?: boolean): CSSProperties => ({
  background: "var(--a2ui-color-control, var(--a2ui-color-surface, transparent))",
  color: "var(--a2ui-color-text-default, currentColor)",
  border: `1px solid ${
    invalid
      ? "var(--a2ui-color-border-danger, #e11d48)"
      : "var(--a2ui-color-border-control, var(--a2ui-color-border-default, var(--a2-line)))"
  }`,
  borderRadius: "var(--a2ui-radius-md, 8px)",
});

function ButtonComponent(p: P) {
  const aria = useA2uiAccessibility();
  const [copied, setCopied] = useState(false);
  const labelNode =
    (p.child as ReactNode) ??
    (p.children as ReactNode) ??
    (str(p.label ?? p.text) || null);
  const Icon = iconFor(str(p.icon));
  const check = evaluateChecks(p.checks);
  const disabled = Boolean(p.disabled || p.loading || check?.blocks);
  const variant = str(p.variant) || "default";
  const color = str(p.color) || "primary";
  const size = str(p.size) || "lg";
  const pill = p.pill !== false;

  const isDanger = color === "danger";
  const isPrimary = variant === "primary" || variant === "solid";
  const isSoft = variant === "soft";
  const isBorderless = variant === "borderless" || variant === "ghost";

  const bg = isDanger
    ? isPrimary
      ? "var(--a2ui-color-danger-solid, #e11d48)"
      : isSoft
        ? "var(--a2ui-color-danger, rgba(244,63,94,0.1))"
        : "transparent"
    : isPrimary
      ? "var(--a2ui-color-accent, var(--a2-accent))"
      : isSoft
        ? "var(--a2ui-color-surface-secondary, var(--a2-well))"
        : "transparent";

  const fg = isDanger
    ? isPrimary
      ? "#ffffff"
      : "var(--a2ui-color-text-danger, #e11d48)"
    : isPrimary
      ? "var(--a2ui-color-on-accent, #ffffff)"
      : "var(--a2ui-color-text-default, currentColor)";

  const border =
    isPrimary || isBorderless
      ? "transparent"
      : isDanger
        ? "var(--a2ui-color-border-danger, rgba(244,63,94,0.4))"
        : "var(--a2ui-color-border-default, var(--a2-line))";

  const handleClick = (e: MouseEvent<HTMLButtonElement>) => {
    e.stopPropagation();
    if (p.submit && e.currentTarget.form !== null) return;
    const href = str(p.href).trim();
    if (href) {
      if (/^(https?:|mailto:|\/)/i.test(href)) {
        window.open(href, "_blank", "noopener,noreferrer");
      }
      return;
    }
    const copyText = str(p.copy);
    if (copyText) {
      void navigator.clipboard?.writeText(copyText).catch(() => {});
      setCopied(true);
      setTimeout(() => setCopied(false), 1200);
      return;
    }
    if (typeof p.onClick === "function") {
      (p.onClick as (args: object) => void)({});
    }
  };

  return (
    <button
      {...aria}
      type={p.submit ? "submit" : "button"}
      disabled={disabled}
      title={check?.message}
      aria-busy={p.loading ? true : undefined}
      aria-label={
        (aria["aria-label"] as string | undefined) ??
        (!labelNode && Icon ? str(p.icon) : undefined)
      }
      onClick={handleClick}
      className={cn(
        "inline-flex items-center justify-center gap-1.5 font-medium transition hover:opacity-90 disabled:pointer-events-none disabled:opacity-45",
        Boolean(p.block) && "w-full",
      )}
      style={{
        height: size === "sm" ? "28px" : size === "md" ? "32px" : "36px",
        paddingInline: p.uniform ? 0 : size === "sm" ? "10px" : "14px",
        width: p.uniform
          ? size === "sm"
            ? "28px"
            : size === "md"
              ? "32px"
              : "36px"
          : p.block
            ? "100%"
            : undefined,
        fontSize: size === "sm" ? "12px" : "13px",
        borderRadius: pill ? "9999px" : "var(--a2ui-radius-md, 8px)",
        background: bg,
        color: fg,
        border: `1px solid ${border}`,
        flexGrow: typeof p.weight === "number" ? p.weight : undefined,
      }}
    >
      {copied ? (
        <Check className="size-3.5" />
      ) : Icon ? (
        <Icon className="size-3.5" aria-hidden />
      ) : null}
      {labelNode}
    </button>
  );
}

function PressableComponent(p: P) {
  const aria = useA2uiAccessibility();
  const style = containerStyle(p, {
    display: "flex",
    direction: "column",
    gap: "8px",
  });
  const href = str(p.href).trim();
  const handleClick = () => {
    if (p.disabled) return;
    if (href && /^(https?:|mailto:|\/)/i.test(href)) {
      window.open(href, "_blank", "noopener,noreferrer");
      return;
    }
    if (typeof p.onClick === "function") {
      (p.onClick as (args: object) => void)({});
    }
  };
  return (
    <button
      {...aria}
      type="button"
      disabled={Boolean(p.disabled)}
      title={typeof p.tooltip === "string" ? p.tooltip : undefined}
      aria-pressed={typeof p.ariaPressed === "boolean" ? p.ariaPressed : undefined}
      onClick={handleClick}
      style={{ ...style, cursor: p.disabled ? "not-allowed" : "pointer", textAlign: "left" }}
      className="transition hover:opacity-90 disabled:opacity-50"
    >
      {p.children as ReactNode}
    </button>
  );
}

function FormComponent(p: P) {
  const aria = useA2uiAccessibility();
  const style = containerStyle(p, {
    display: "flex",
    direction: "column",
    gap: "12px",
  });
  return (
    <form
      {...aria}
      aria-label={typeof p.label === "string" ? p.label : undefined}
      onSubmit={(e) => {
        e.preventDefault();
        if (typeof p.onSubmit === "function") {
          (p.onSubmit as (args: object) => void)({});
        }
      }}
      style={style}
    >
      {p.children as ReactNode}
    </form>
  );
}

function TextFieldComponent(p: P) {
  const aria = useA2uiAccessibility();
  const id = useId();
  const [val, setVal] = useBound<string>(
    p.value != null ? str(p.value) : undefined,
    typeof p.setValue === "function" ? (p.setValue as (v: string) => void) : undefined,
    "",
  );
  const check = evaluateChecks(p.checks);
  const invalid = Boolean(p.invalid || check?.blocks);
  const variant = str(p.variant) || "text";
  const inputType =
    variant === "email" ||
    variant === "password" ||
    variant === "number" ||
    variant === "tel" ||
    variant === "url" ||
    variant === "search"
      ? variant
      : "text";
  const size = str(p.size);

  return (
    <FieldShell
      id={id}
      label={typeof p.label === "string" ? p.label : undefined}
      required={Boolean(p.required)}
      check={check}
      weight={num(p.weight)}
    >
      <input
        {...aria}
        id={id}
        name={typeof p.name === "string" ? p.name : undefined}
        type={inputType}
        value={val}
        placeholder={typeof p.placeholder === "string" ? p.placeholder : undefined}
        required={Boolean(p.required)}
        disabled={Boolean(p.disabled)}
        aria-invalid={invalid || undefined}
        onFocus={p.autoSelect ? (e) => e.currentTarget.select() : undefined}
        onChange={(e) => setVal(e.target.value)}
        className="w-full min-w-0 px-3 text-[13px] outline-none transition focus:ring-2"
        style={{
          ...inputBaseStyle(invalid),
          height: size === "sm" ? "30px" : size === "lg" ? "40px" : "34px",
          borderRadius: p.pill ? "9999px" : "var(--a2ui-radius-md, 8px)",
        }}
      />
    </FieldShell>
  );
}

function TextAreaComponent(p: P) {
  const aria = useA2uiAccessibility();
  const id = useId();
  const [val, setVal] = useBound<string>(
    typeof p.value === "string" ? p.value : undefined,
    typeof p.setValue === "function" ? (p.setValue as (v: string) => void) : undefined,
    "",
  );
  const check = evaluateChecks(p.checks);
  const invalid = Boolean(p.invalid || check?.blocks);

  return (
    <FieldShell
      id={id}
      label={typeof p.label === "string" ? p.label : undefined}
      required={Boolean(p.required)}
      check={check}
      weight={num(p.weight)}
    >
      <textarea
        {...aria}
        id={id}
        name={typeof p.name === "string" ? p.name : undefined}
        value={val}
        rows={num(p.rows) ?? 3}
        placeholder={typeof p.placeholder === "string" ? p.placeholder : undefined}
        required={Boolean(p.required)}
        disabled={Boolean(p.disabled)}
        aria-invalid={invalid || undefined}
        onChange={(e) => setVal(e.target.value)}
        className="w-full min-w-0 px-3 py-2 text-[13px] outline-none transition focus:ring-2"
        style={inputBaseStyle(invalid)}
      />
    </FieldShell>
  );
}

function SelectComponent(p: P) {
  const aria = useA2uiAccessibility();
  const id = useId();
  const [val, setVal] = useBound<string>(
    typeof p.value === "string" ? p.value : undefined,
    typeof p.setValue === "function" ? (p.setValue as (v: string) => void) : undefined,
    "",
  );
  const options = normalizeOptions(p.options);
  const check = evaluateChecks(p.checks);

  return (
    <FieldShell
      id={id}
      label={typeof p.label === "string" ? p.label : undefined}
      required={Boolean(p.required)}
      check={check}
      right={
        p.clearable && val ? (
          <button
            type="button"
            onClick={() => setVal("")}
            className="text-[11px] hover:underline"
            style={{ color: "var(--a2ui-color-text-secondary, var(--muted-foreground))" }}
          >
            {str(p.clearLabel) || "Clear"}
          </button>
        ) : null
      }
    >
      <UiSelect
        value={val}
        onValueChange={setVal}
        disabled={Boolean(p.disabled)}
        name={typeof p.name === "string" ? p.name : undefined}
      >
        <SelectTrigger
          {...aria}
          id={id}
          className={cn("h-8.5 w-full text-[13px]", Boolean(p.pill) && "rounded-full")}
          style={inputBaseStyle(Boolean(check?.blocks))}
        >
          <SelectValue placeholder={str(p.placeholder) || "Select..."} />
        </SelectTrigger>
        <SelectContent>
          {options.map((o) => (
            <SelectItem key={o.value} value={o.value}>
              {o.label}
            </SelectItem>
          ))}
        </SelectContent>
      </UiSelect>
    </FieldShell>
  );
}

function CheckBoxComponent(p: P) {
  const aria = useA2uiAccessibility();
  const id = useId();
  const [checked, setChecked] = useBound<boolean>(
    typeof p.value === "boolean" ? p.value : undefined,
    typeof p.setValue === "function" ? (p.setValue as (v: boolean) => void) : undefined,
    false,
  );
  const check = evaluateChecks(p.checks);

  return (
    <div className="flex flex-col gap-1" style={{ flexGrow: num(p.weight) }}>
      <label htmlFor={id} className="inline-flex cursor-pointer items-center gap-2 text-[13px]">
        <Checkbox
          {...aria}
          id={id}
          checked={checked}
          disabled={Boolean(p.disabled)}
          required={Boolean(p.required)}
          className={p.shape === "circle" ? "rounded-full" : undefined}
          onCheckedChange={(v) => setChecked(v === true)}
        />
        <span
          className={cn(Boolean(p.lineThrough) && checked && "line-through opacity-70")}
          style={{ color: "var(--a2ui-color-text-default, currentColor)" }}
        >
          {str(p.label)}
        </span>
      </label>
      {check ? (
        <span
          className="text-[11.5px]"
          style={{ color: "var(--a2ui-color-text-danger, #e11d48)" }}
        >
          {check.message}
        </span>
      ) : null}
    </div>
  );
}

function RadioComponent(p: P) {
  const aria = useA2uiAccessibility();
  const id = useId();
  const value = str(p.value);
  return (
    <label htmlFor={id} className="inline-flex cursor-pointer items-center gap-2 text-[13px]">
      <RadioGroupItem
        {...aria}
        id={id}
        value={value}
        disabled={Boolean(p.disabled)}
      />
      <span>{str(p.label)}</span>
    </label>
  );
}

function RadioGroupComponent(p: P) {
  const aria = useA2uiAccessibility();
  const id = useId();
  const [val, setVal] = useBound<string>(
    typeof p.value === "string" ? p.value : undefined,
    typeof p.setValue === "function" ? (p.setValue as (v: string) => void) : undefined,
    "",
  );
  const options = normalizeOptions(p.options);
  const check = evaluateChecks(p.checks);
  const isCol = p.direction === "col";

  return (
    <FieldShell
      id={id}
      label={typeof p.label === "string" ? p.label : undefined}
      required={Boolean(p.required)}
      check={check}
    >
      <RadioGroup
        {...aria}
        id={id}
        value={val}
        onValueChange={setVal}
        disabled={Boolean(p.disabled)}
        name={typeof p.name === "string" ? p.name : undefined}
        className={isCol ? "flex flex-col gap-2" : "flex flex-wrap gap-3"}
      >
        {options.map((o) => {
          const itemId = `${id}-${o.value}`;
          const active = val === o.value;
          const isCard = p.variant === "cards";
          const isPill = p.variant === "pills";
          return (
            <label
              key={o.value}
              htmlFor={itemId}
              className={cn(
                "flex cursor-pointer items-start gap-2 text-[13px] transition",
                isCard && "rounded-lg border px-3 py-2",
                isPill && "rounded-full border px-3 py-1",
              )}
              style={
                isCard || isPill
                  ? {
                      borderColor: active
                        ? "var(--a2ui-color-accent, var(--a2-accent))"
                        : "var(--a2ui-color-border-default, var(--a2-line))",
                      background: active
                        ? "var(--a2ui-color-surface-soft, rgba(128,128,128,0.06))"
                        : undefined,
                    }
                  : undefined
              }
            >
              <RadioGroupItem id={itemId} value={o.value} className="mt-0.5" />
              <span className="flex flex-col">
                <span className="font-medium">{o.label}</span>
                {o.description ? (
                  <span
                    className="text-[11.5px]"
                    style={{
                      color:
                        "var(--a2ui-color-text-secondary, var(--muted-foreground))",
                    }}
                  >
                    {o.description}
                  </span>
                ) : null}
              </span>
            </label>
          );
        })}
      </RadioGroup>
    </FieldShell>
  );
}

function SliderComponent(p: P) {
  const aria = useA2uiAccessibility();
  const id = useId();
  const min = num(p.min) ?? 0;
  const max = num(p.max) ?? 100;
  const step =
    num(p.steps) && (num(p.steps) ?? 0) > 0
      ? (max - min) / (num(p.steps) ?? 1)
      : (num(p.step) ?? 1);

  const [val, setVal] = useBound<number>(
    num(p.value),
    typeof p.setValue === "function" ? (p.setValue as (v: number) => void) : undefined,
    min,
  );
  const check = evaluateChecks(p.checks);
  const unit = str(p.unit);

  return (
    <FieldShell
      id={id}
      label={typeof p.label === "string" ? p.label : undefined}
      check={check}
      weight={num(p.weight)}
      right={
        <span
          className="text-[12px] font-medium tabular-nums"
          style={{ color: "var(--a2ui-color-text-secondary, var(--muted-foreground))" }}
        >
          {val}
          {unit}
        </span>
      }
    >
      <UiSlider
        {...aria}
        id={id}
        min={min}
        max={max}
        step={step}
        value={[val]}
        disabled={Boolean(p.disabled)}
        onValueChange={(arr) => {
          if (typeof arr[0] === "number") setVal(arr[0]);
        }}
      />
    </FieldShell>
  );
}

function SegmentedControlComponent(p: P) {
  const aria = useA2uiAccessibility();
  const id = useId();
  const options = normalizeOptions(p.options);
  const [val, setVal] = useBound<string>(
    typeof p.value === "string" ? p.value : undefined,
    typeof p.setValue === "function" ? (p.setValue as (v: string) => void) : undefined,
    options[0]?.value ?? "",
  );
  const check = evaluateChecks(p.checks);
  const pill = p.pill !== false;

  return (
    <FieldShell
      id={id}
      label={typeof p.label === "string" ? p.label : undefined}
      check={check}
    >
      <div
        {...aria}
        id={id}
        role="radiogroup"
        className={cn(
          "inline-flex flex-wrap gap-0.5 border p-0.5",
          p.block ? "w-full" : "w-fit",
        )}
        style={{
          borderColor: "var(--a2ui-color-border-default, var(--a2-line))",
          background: "var(--a2ui-color-surface-secondary, var(--a2-well))",
          borderRadius: pill ? "9999px" : "var(--a2ui-radius-md, 8px)",
        }}
      >
        {options.map((o) => {
          const active = val === o.value;
          return (
            <button
              key={o.value}
              type="button"
              role="radio"
              aria-checked={active}
              disabled={Boolean(p.disabled)}
              onClick={() => setVal(o.value)}
              className={cn(
                "px-3 py-1 text-[12.5px] font-medium transition",
                Boolean(p.block) && "flex-1",
              )}
              style={{
                borderRadius: pill ? "9999px" : "var(--a2ui-radius-sm, 6px)",
                background: active
                  ? "var(--a2ui-color-surface, var(--a2-surface))"
                  : "transparent",
                color: active
                  ? "var(--a2ui-color-text-default, currentColor)"
                  : "var(--a2ui-color-text-secondary, var(--muted-foreground))",
                boxShadow: active
                  ? "var(--a2ui-shadow-xs, 0 1px 2px rgba(0,0,0,0.08))"
                  : undefined,
              }}
            >
              {o.label}
            </button>
          );
        })}
      </div>
    </FieldShell>
  );
}

function ChoicePickerComponent(p: P) {
  const aria = useA2uiAccessibility();
  const id = useId();
  const options = normalizeOptions(p.options);
  const multi = p.variant === "multipleSelection";
  const chips = p.displayStyle === "chips";
  const [filter, setFilter] = useState("");
  const [val, setVal] = useBound<string[]>(
    Array.isArray(p.value) ? (p.value as string[]) : undefined,
    typeof p.setValue === "function"
      ? (p.setValue as (v: string[]) => void)
      : undefined,
    [],
  );
  const selected = Array.isArray(val) ? val : [];
  const check = evaluateChecks(p.checks);
  const visible = filter
    ? options.filter((o) =>
        `${o.label} ${o.value}`.toLowerCase().includes(filter.toLowerCase()),
      )
    : options;

  const toggle = (v: string) => {
    if (p.disabled) return;
    if (multi) {
      setVal(
        selected.includes(v)
          ? selected.filter((x) => x !== v)
          : [...selected, v],
      );
    } else {
      setVal([v]);
    }
  };

  return (
    <FieldShell
      id={id}
      label={typeof p.label === "string" ? p.label : undefined}
      required={Boolean(p.required)}
      check={check}
      weight={num(p.weight)}
    >
      {p.filterable ? (
        <div className="relative mb-1">
          <Search className="pointer-events-none absolute left-2.5 top-1/2 size-3.5 -translate-y-1/2 opacity-50" />
          <input
            type="text"
            value={filter}
            onChange={(e) => setFilter(e.target.value)}
            placeholder="Filter options..."
            className="h-7.5 w-full pl-8 pr-2 text-[12px] outline-none"
            style={inputBaseStyle()}
          />
        </div>
      ) : null}
      <div
        {...aria}
        id={id}
        className={chips ? "flex flex-wrap gap-1.5" : "flex flex-col gap-2"}
      >
        {visible.map((o) => {
          const on = selected.includes(o.value);
          if (chips) {
            return (
              <button
                key={o.value}
                type="button"
                disabled={Boolean(p.disabled)}
                onClick={() => toggle(o.value)}
                className="inline-flex items-center gap-1 rounded-full border px-3 py-1 text-[12.5px] font-medium transition"
                style={{
                  borderColor: on
                    ? "var(--a2ui-color-accent, var(--a2-accent))"
                    : "var(--a2ui-color-border-default, var(--a2-line))",
                  background: on
                    ? "var(--a2ui-color-surface-secondary, rgba(139,92,246,0.12))"
                    : "transparent",
                  color: on
                    ? "var(--a2ui-color-accent, var(--a2-accent))"
                    : "var(--a2ui-color-text-default, currentColor)",
                }}
              >
                {on ? <Check className="size-3" /> : null}
                {o.label}
              </button>
            );
          }
          return (
            <label
              key={o.value}
              className="inline-flex cursor-pointer items-center gap-2 text-[13px]"
            >
              <Checkbox
                checked={on}
                disabled={Boolean(p.disabled)}
                onCheckedChange={() => toggle(o.value)}
              />
              <span>{o.label}</span>
            </label>
          );
        })}
      </div>
    </FieldShell>
  );
}

function DateTimeInputComponent(p: P) {
  const aria = useA2uiAccessibility();
  const id = useId();
  const [val, setVal] = useBound<string>(
    typeof p.value === "string" ? p.value : undefined,
    typeof p.setValue === "function" ? (p.setValue as (v: string) => void) : undefined,
    "",
  );
  const check = evaluateChecks(p.checks);
  const enableDate = p.enableDate !== false;
  const enableTime = Boolean(p.enableTime);
  const inputType = !enableDate && enableTime
    ? "time"
    : enableTime
      ? "datetime-local"
      : "date";
  const stepSeconds =
    typeof p.timeStep === "number" && p.timeStep > 0 ? p.timeStep * 60 : undefined;

  return (
    <FieldShell
      id={id}
      label={typeof p.label === "string" ? p.label : undefined}
      required={Boolean(p.required)}
      check={check}
      weight={num(p.weight)}
      right={
        p.clearable && val ? (
          <button
            type="button"
            onClick={() => setVal("")}
            aria-label="Clear date"
            className="opacity-60 hover:opacity-100"
          >
            <X className="size-3.5" />
          </button>
        ) : null
      }
    >
      <input
        {...aria}
        id={id}
        type={inputType}
        value={val}
        min={typeof p.min === "string" ? p.min : undefined}
        max={typeof p.max === "string" ? p.max : undefined}
        step={stepSeconds}
        disabled={Boolean(p.disabled)}
        required={Boolean(p.required)}
        placeholder={typeof p.placeholder === "string" ? p.placeholder : undefined}
        onChange={(e) => setVal(e.target.value)}
        className={cn(
          "h-8.5 px-3 text-[13px] outline-none",
          p.block ? "w-full" : "w-full @[480px]:w-fit",
        )}
        style={inputBaseStyle(Boolean(check?.blocks))}
      />
    </FieldShell>
  );
}

export const inputStandardRenderers = {
  Button: ButtonComponent,
  Pressable: PressableComponent,
  Form: FormComponent,
  TextField: TextFieldComponent,
  TextArea: TextAreaComponent,
  Select: SelectComponent,
  CheckBox: CheckBoxComponent,
  Radio: RadioComponent,
  RadioGroup: RadioGroupComponent,
  Slider: SliderComponent,
  SegmentedControl: SegmentedControlComponent,
  ChoicePicker: ChoicePickerComponent,
  DateTimeInput: DateTimeInputComponent,
};
