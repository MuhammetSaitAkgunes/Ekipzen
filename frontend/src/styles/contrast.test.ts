import { readFileSync } from "node:fs";
import { expect, test } from "vitest";

const css = readFileSync("src/styles/tokens.css", "utf8");

/** Bloktaki renkler; `var(--ad)` ilk tanımına kadar izlenir. */
const colorsOf = (selector: string) => {
  const block = css.split(selector)[1]?.split("}")[0] ?? "";
  return new Map([...block.matchAll(/(--[\w-]+):\s*([^;]+);/g)].map((match) => [match[1]!, match[2]!]));
};

const light = colorsOf(":root {");
const night = new Map([...light, ...colorsOf(".ez-night {")]);

const resolve = (theme: Map<string, string>, name: string): string => {
  const value = theme.get(name) ?? "";
  const reference = /^var\((--[\w-]+)\)$/.exec(value)?.[1];
  return reference ? resolve(theme, reference) : value;
};

const luminance = (hex: string) => {
  const [red, green, blue] = [1, 3, 5]
    .map((start) => parseInt(hex.slice(start, start + 2), 16) / 255)
    .map((channel) => (channel <= 0.03928 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4));
  return 0.2126 * red! + 0.7152 * green! + 0.0722 * blue!;
};

const contrast = (a: string, b: string) => {
  const [dark, bright] = [luminance(a), luminance(b)].sort((x, y) => x - y);
  return (bright! + 0.05) / (dark! + 0.05);
};

const pairs = [
  ["--ez-text", "--ez-surface"], ["--ez-text-2", "--ez-surface"], ["--ez-text-2", "--ez-surface-2"],
  ["--ez-text-3", "--ez-surface"], ["--ez-text-3", "--ez-bg"], ["--ez-link", "--ez-surface"], ["--ez-link", "--ez-bg"],
  ["--ez-on-primary", "--ez-primary"], ["--ez-danger", "--ez-surface"], ["--ez-danger", "--ez-danger-soft"],
  ["--ez-success", "--ez-success-soft"],
] as const;

const cases = [
  ...pairs.map((pair) => ["gündüz", light, ...pair] as const),
  ["gündüz", light, "--ez-warning", "--ez-warning-soft"] as const,
  ["gündüz", light, "--ez-primary", "--ez-primary-soft"] as const,
  ...pairs.map((pair) => ["gece", night, ...pair] as const),
];

test.each(cases)("%s: %3$s, %4$s üstünde okunur (WCAG AA)", (_, theme, text, ground) => {
  expect(contrast(resolve(theme, text), resolve(theme, ground))).toBeGreaterThanOrEqual(4.5);
});
