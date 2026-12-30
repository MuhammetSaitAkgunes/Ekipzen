import type { DayKind, LeaveStatus, MovementKind, WorkDay, Weekday, WorkPattern } from "../api/leaves";
import { today } from "../ui/dates";

export const dayKinds: Record<DayKind, string> = {
  Work: "Çalışma günü",
  WeeklyRest: "Hafta tatili",
  Off: "Çalışılmayan gün",
};

export const weekdays: Record<Weekday, string> = {
  Monday: "Pazartesi",
  Tuesday: "Salı",
  Wednesday: "Çarşamba",
  Thursday: "Perşembe",
  Friday: "Cuma",
  Saturday: "Cumartesi",
  Sunday: "Pazar",
};

export const statuses: Record<LeaveStatus, string> = {
  Pending: "Onay bekliyor",
  Approved: "Onaylandı",
  Rejected: "Reddedildi",
  Cancelled: "İptal edildi",
};

export const tones: Record<LeaveStatus, "success" | "warning" | "neutral"> = {
  Pending: "warning",
  Approved: "success",
  Rejected: "neutral",
  Cancelled: "neutral",
};

export const movementKinds: Record<MovementKind, string> = {
  Opening: "Açılış bakiyesi",
  Adjustment: "Düzeltme",
  Usage: "Kullanılan izin",
  UsageReversal: "İptal edilen izin geri döndü",
};

const number = new Intl.NumberFormat("tr-TR", { maximumFractionDigits: 1 });
const signed = new Intl.NumberFormat("tr-TR", { maximumFractionDigits: 1, signDisplay: "exceptZero" });

/** `3.5` → `3,5 gün` */
export const formatDays = (days: number) => `${number.format(days)} gün`;

/** `-3.5` → `-3,5` */
export const formatChange = (days: number) => signed.format(days);

/** Kutudaki gün: `7,5` → `7.5`. Okunamıyorsa `null`. */
export const parseDays = (text: string) => (/^-?\d{1,3}([.,]\d)?$/.test(text.trim()) ? Number(text.trim().replace(",", ".")) : null);

/** `450` → `7:30` */
export const toHours = (minutes: number) => `${Math.floor(minutes / 60)}:${String(minutes % 60).padStart(2, "0")}`;

/** Kutudaki süre dakika olarak: `9`, `7:30` ya da `7,5`. Okunamıyorsa `null`. */
export const parseHours = (text: string) => {
  const [, hours, minutes, tenths] = /^(\d{1,2})(?::([0-5]\d)|[.,](\d))?$/.exec(text.trim()) ?? [];
  return hours === undefined ? null : Number(hours) * 60 + Number(minutes ?? 0) + Number(tenths ?? 0) * 6;
};

/** Aynı geçen art arda günler birleşir: `Pazartesi - Cuma: 9:00 saat`. */
export const summarizeWeek = (days: WorkDay[]) => {
  const describe = ({ kind, minutes }: WorkDay) => (kind === "Work" ? `${toHours(minutes)} saat` : dayKinds[kind].toLocaleLowerCase("tr"));
  const groups: { first: Weekday; last: Weekday; text: string }[] = [];
  for (const day of days) {
    const text = describe(day);
    const previous = groups.at(-1);
    if (previous?.text === text) previous.last = day.day;
    else groups.push({ first: day.day, last: day.day, text });
  }
  return groups.map(({ first, last, text }) => `${weekdays[first]}${first === last ? "" : ` - ${weekdays[last]}`}: ${text}`);
};

/** Bugün geçerli düzen; liste en yenisinden eskiye gelir. */
export const currentPattern = (patterns: WorkPattern[] = []) => patterns.find(({ effectiveFrom }) => effectiveFrom <= today());

export const totalMinutes = (days: WorkDay[]) => days.reduce((sum, { minutes }) => sum + minutes, 0);
