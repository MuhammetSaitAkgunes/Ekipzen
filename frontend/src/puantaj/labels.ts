import type { DayKind, EntryKind, IssueKind, TimesheetDay, TimesheetIssue } from "../api/timesheets";
import { formatDate } from "../ui/dates";

/** Hücredeki kısa işaret ve anlamı. Renk tek başına bir şey söylemez. */
export const dayKinds: Record<DayKind, { mark: string; text: string }> = {
  Work: { mark: "·", text: "Çalıştı" },
  HalfHoliday: { mark: "½", text: "Arife, yarım gün çalıştı" },
  Holiday: { mark: "★", text: "Resmî tatil" },
  WeeklyRest: { mark: "–", text: "Hafta tatili" },
  Off: { mark: "–", text: "Çalışılmayan gün" },
  AnnualLeave: { mark: "İz", text: "Yıllık izin" },
  PaidLeave: { mark: "İz", text: "Ücretli izin" },
  Missing: { mark: "✕", text: "Eksik gün" },
  Unknown: { mark: "?", text: "Belirsiz" },
  OutsideEmployment: { mark: "", text: "Çalışma döneminin dışında" },
};

export const entryKinds: Record<EntryKind, string> = {
  Absence: "Eksik gün",
  Overtime: "Fazla çalışma",
  ExtraHours: "Fazla süreli çalışma",
  RestDayWork: "Hafta tatilinde çalışma",
  HolidayWork: "Resmî tatilde çalışma",
  MealDays: "Yemek günü",
};

const issues: Record<IssueKind, string> = {
  WorkPatternMissing: "Bu günden itibaren çalışma düzeni girilmemiş. Düzen yazılınca günler kendiliğinden dolar.",
  LeavePending: "Onay bekleyen izin var. Karar verilince ay kendiliğinden düzelir.",
  LeaveUnreadable: "Bir izin kaydı okunamıyor.",
  EntryUnreadable: "Eksik günün nedeni okunamıyor. Kaydı geri alıp yeniden yazın.",
  EntryOverlapsLeave: "Aynı günde hem izin ya da rapor hem puantaj kaydı var. İzin sayıldı; kaydı düzeltin ya da geri alın.",
  EntryOutsideEmployment: "Kaydın günü çalışma döneminin dışında kaldı ve sayılmadı. Düzeltin ya da geri alın.",
  WorkDoesNotFitDay: "Yazılan tatil çalışması günün türüne uymuyor; çalışma düzeni sonradan değişmiş olabilir. Kaydı düzeltin.",
  MealDaysInTwoPeriods: "Kişi bu ay işten çıkıp yeniden girmiş; ayın tamamına yazılan yemek gününün hangi döneme ait olduğu bilinmiyor. Kaydı geri alın.",
  PartTimePremiumDays: "Kısmi süreli çalışanın prim günü burada hesaplanmaz; müşavir çalışılan saatten bulur.",
  MealDaysExceedWorkedDays: "Yemek günü, çalışılan günden çok.",
  DailyLimitExceeded: "Günlük çalışma 11 saati aşıyor.",
  ExtraHoursAboveWeeklyLimit: "Haftalık düzenle birlikte 45 saat aşılıyor; aşan kısım fazla çalışma yazılmalı.",
  OvertimeOnRestDay: "Tatil gününe fazla çalışma yazılmış, tatil çalışması yazılmamış. Çalışmanın türünü denetleyin.",
  YearlyOvertimeExceeded: "Yıl başından beri fazla çalışma 270 saati aştı.",
};

/** Sorunun çözüldüğü öteki ekran. */
export const solvedIn: Partial<Record<IssueKind, "workPatterns" | "leaves">> = { WorkPatternMissing: "workPatterns", LeavePending: "leaves" };

export const describeIssue = ({ kind, date }: Pick<TimesheetIssue, "kind" | "date">) => (date ? `${formatDate(date)}: ${issues[kind]}` : issues[kind]);

const hours = new Intl.NumberFormat("tr-TR", { maximumFractionDigits: 1 });

/** `90` → `1,5` */
export const formatHours = (minutes: number) => hours.format(minutes / 60);

/** Günün tam anlatımı; hücrenin üstünde ve ekran okuyucuda. */
export const describeDay = ({ date, kind, holiday, reason, workedMinutes }: TimesheetDay) =>
  [
    `${formatDate(date)}: ${dayKinds[kind].text}`,
    reason,
    holiday,
    workedMinutes > 0 && `${formatHours(workedMinutes)} saat ek çalışma`,
  ].filter(Boolean).join(", ");

export const formatCount = (count: number | null) => (count === null ? "?" : String(count));
