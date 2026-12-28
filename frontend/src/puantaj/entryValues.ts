import { ApiError } from "../api/client";
import type { EntryDetails, EntryKind, Month } from "../api/timesheets";
import { parseHours } from "../izin/fields";
import { entryKinds, formatHours } from "./labels";
import { lastDay } from "./month";

/** Rapor puantaj kaydı değil izindir; formda yan yana dururlar. */
export const SICK_REPORT = "SickReport";
export type FormKind = EntryKind | typeof SICK_REPORT;

export type Values = { kind: FormKind; startDate: string; endDate: string; hours: string; mealDays: string; reason: string; note: string };

const { Absence, ...others } = entryKinds;
export const formKinds: Record<FormKind, string> = { Absence, [SICK_REPORT]: "İstirahat raporu", ...others };

export const emptyValues: Values = { kind: "Absence", startDate: "", endDate: "", hours: "", mealDays: "", reason: "", note: "" };

export const isRange = (kind: FormKind) => kind === "Absence" || kind === SICK_REPORT;
export const isWork = (kind: FormKind) => !isRange(kind) && kind !== "MealDays";

export const toValues = (entry: EntryDetails): Values => ({
  kind: entry.kind,
  startDate: entry.startDate ?? "",
  endDate: entry.endDate ?? "",
  hours: entry.minutes === null ? "" : formatHours(entry.minutes),
  mealDays: String(entry.mealDays ?? ""),
  reason: entry.reason ?? "",
  note: entry.note ?? "",
});

const unreadable = (field: string, message: string) => new ApiError(400, message, { errors: { [`Entry.${field}`]: [message] } });

const toNumber = (text: string, parse: (text: string) => number | null, field: string, message: string) => {
  if (text.trim() === "") return null;
  const value = parse(text);
  if (value === null) throw unreadable(field, message);
  return value;
};

const parseDays = (text: string) => (/^\d{1,2}$/.test(text.trim()) ? Number(text) : null);

const datesOf = (values: Values, month: Month) => {
  if (values.kind === "MealDays") return { startDate: `${month}-01`, endDate: lastDay(month) };
  const startDate = values.startDate || null;
  return { startDate, endDate: isRange(values.kind) ? values.endDate || null : startDate };
};

/**
 * Yalnız seçilen türün kutuları gider; tür değişince gizlenen değer gönderilmez.
 * @throws {ApiError} Sayı okunamıyorsa; kutusunun altında görünür.
 */
export const toEntry = (values: Values, month: Month): Omit<EntryDetails, "kind"> & { kind: FormKind } => ({
  kind: values.kind,
  ...datesOf(values, month),
  minutes: isWork(values.kind) ? toNumber(values.hours, parseHours, "Minutes", "Süreyi 1,5 gibi yazın.") : null,
  mealDays: values.kind === "MealDays" ? toNumber(values.mealDays, parseDays, "MealDays", "Gün sayısını rakamla yazın.") : null,
  reason: values.kind === "Absence" ? values.reason || null : null,
  note: values.note.trim() || null,
});
