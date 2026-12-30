import { useSearchParams } from "react-router";
import type { Month } from "../api/timesheets";
import { today } from "../ui/dates";

const title = new Intl.DateTimeFormat("tr-TR", { month: "long", year: "numeric", timeZone: "UTC" });

const toDate = (month: Month) => new Date(`${month}-01T00:00:00Z`);
const toMonth = (date: Date) => date.toISOString().slice(0, 7);

/** `2026-11` → `Kasım 2026` */
export const formatMonth = (month: Month) => title.format(toDate(month));

export const addMonths = (month: Month, count: number) => {
  const date = toDate(month);
  date.setUTCMonth(date.getUTCMonth() + count);
  return toMonth(date);
};

/** Yılın on iki ayı, sırayla. */
export const monthsOf = (year: string): Month[] => Array.from({ length: 12 }, (_, index) => `${year}-${String(index + 1).padStart(2, "0")}`);

/** Ayın son günü, `2026-11-30`. */
export const lastDay = (month: Month) => {
  const date = toDate(addMonths(month, 1));
  date.setUTCDate(0);
  return date.toISOString().slice(0, 10);
};

/** Açık ay adrestedir (`?ay=2026-11`): sayfa yenilenince ve kişiden geri dönünce kaybolmaz. @param initial Adreste ay yokken açılan. */
export function useMonth(initial: Month = today().slice(0, 7)) {
  const [params, setParams] = useSearchParams();
  const asked = params.get("ay") ?? "";
  const month = /^20\d\d-(0[1-9]|1[0-2])$/.test(asked) ? asked : initial;
  return { month, setMonth: (next: Month) => setParams({ ay: next }, { replace: true }) };
}
