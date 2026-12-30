import type { TimesheetTotals } from "../api/timesheets";
import { Section } from "../ui/Section";
import { Sums } from "../ui/Sums";
import { formatCount, formatHours } from "./labels";

const withDays = (days: number, minutes: number) => (days > 0 ? `${days} gün, ${formatHours(minutes)} saat` : "");
const hours = (minutes: number) => (minutes > 0 ? `${formatHours(minutes)} saat` : "");
const days = (count: number) => (count > 0 ? String(count) : "");

/** Ayın toplamları. İlk üçü her ay, ötekiler yalnız olduğunda yazar. */
export function TotalsSection({ totals }: { totals: TimesheetTotals }) {
  const always = {
    "Prim günü": formatCount(totals.premiumDays),
    "Çalışılan gün": formatCount(totals.workedDays),
    "Yemek günü": `${formatCount(totals.mealDays)}${totals.mealDaysEntered ? "" : " (çalışılan gün)"}`,
  };
  const whenPresent = {
    "Eksik gün": totals.missingByReason.map(({ reason, days: count }) => `${count} ${reason?.name ?? "nedeni okunamıyor"}`).join(", "),
    "Hafta tatili": days(totals.weeklyRestDays),
    "Çalışılmayan gün": days(totals.offDays),
    "Resmî tatil": days(totals.holidayDays),
    "Yıllık izin": days(totals.annualLeaveDays),
    "Öteki ücretli izin": days(totals.otherPaidLeaveDays),
    "Fazla çalışma": hours(totals.overtimeMinutes),
    "Fazla süreli çalışma": hours(totals.extraHoursMinutes),
    "Hafta tatilinde çalışma": withDays(totals.restDayWorkDays, totals.restDayWorkMinutes),
    "Resmî tatilde çalışma": withDays(totals.holidayWorkDays, totals.holidayWorkMinutes),
  };
  return (
    <Section title="Ay toplamı">
      <Sums rows={[...Object.entries(always), ...Object.entries(whenPresent).filter(([, value]) => value)]} />
    </Section>
  );
}
