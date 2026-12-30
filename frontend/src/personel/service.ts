import { addYears, daysBetween, formatDate } from "../ui/dates";

const MONTHS = 12;
const month = (iso: string) => Number(iso.slice(0, 4)) * MONTHS + Number(iso.slice(5, 7));

/** `2 yıl 9 ay`; ilk ayında `3. günü`, henüz başlamadıysa `Başlangıç: 5 Ocak 2027`. @param until Bugün ya da son çalışma günü. */
export const describeService = (hireDate: string, until: string) => {
  if (hireDate > until) return `Başlangıç: ${formatDate(hireDate)}`;
  // Ayın dolduğu gün: 15'inde giren, ayın 14'ünde henüz o ayı doldurmamıştır.
  const isMonthFull = until.slice(8) >= hireDate.slice(8) || until === addYears(hireDate, Number(until.slice(0, 4)) - Number(hireDate.slice(0, 4)));
  const months = month(until) - month(hireDate) - (isMonthFull ? 0 : 1);
  if (months === 0) return `${daysBetween(hireDate, until) + 1}. günü`;
  const parts = [[Math.floor(months / MONTHS), "yıl"], [months % MONTHS, "ay"]] as const;
  return parts.filter(([count]) => count > 0).map(([count, unit]) => `${count} ${unit}`).join(" ");
};
