import { readFileSync } from "node:fs";
import { expect, test } from "vitest";

const css = readFileSync("src/styles/tokens.css", "utf8");
const [lightBlock = "", darkBlock = ""] = css.split("@media (prefers-color-scheme: dark)");

const colorsOf = (block: string) => new Map([...block.matchAll(/--ez-([\w-]+):\s*(#[0-9a-f]{6});/g)].map((match) => [match[1]!, match[2]!]));

const themes = { açık: colorsOf(lightBlock), koyu: new Map([...colorsOf(lightBlock), ...colorsOf(darkBlock)]) };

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

/** Yazı → üstünde durduğu zeminler. */
const texts: Record<string, string[]> = {
  text: ["bg", "surface", "surface-2", "primary-soft", "accent-soft", "success-soft", "warning-soft", "danger-soft"],
  "text-2": ["bg", "surface", "surface-2", "accent-soft", "success-soft", "warning-soft", "danger-soft"],
  "text-3": ["bg", "surface", "surface-2", "accent-soft"],
  primary: ["bg", "surface", "surface-2", "primary-soft", "success-soft", "warning-soft", "danger-soft"],
  "on-primary": ["primary", "primary-hover"],
  "accent-ink": ["accent-soft"],
  sky: ["sky-soft"], indigo: ["indigo-soft"], plum: ["plum-soft"],
  success: ["success-soft", "surface", "bg", "surface-2"],
  warning: ["warning-soft", "surface", "bg", "surface-2"],
  danger: ["danger-soft", "surface", "bg", "surface-2"],
  "on-night": ["night", "night-2", "night-3"],
  "on-night-2": ["night", "night-2", "night-3"],
  "on-moon": ["moon", "moon-shade"],
  surface: ["text-3"],
};

/** Kutu çizgisi, çizim ve odak halkası → yanında durduğu renkler. */
const shapes: Record<string, string[]> = {
  control: ["surface", "bg"],
  "night-line": ["night", "night-2"],
  moon: ["night", "night-2", "night-3"],
  accent: ["night"],
  "accent-line": ["surface", "accent-soft"],
  focus: ["bg", "surface", "surface-2", "primary-soft", "accent-soft", "success-soft", "warning-soft", "danger-soft"],
};

const casesOf = (pairs: Record<string, string[]>, least: number) =>
  Object.keys(themes).flatMap((theme) => Object.entries(pairs).flatMap(([color, grounds]) => grounds.map((ground) => [theme as keyof typeof themes, color, ground, least] as const)));

test.each([...casesOf(texts, 4.5), ...casesOf(shapes, 3)])("%s tema: %s, %s üstünde seçilir (en az %s)", (theme, color, ground, least) => {
  const colors = themes[theme];
  expect(contrast(colors.get(color)!, colors.get(ground)!)).toBeGreaterThanOrEqual(least);
});
