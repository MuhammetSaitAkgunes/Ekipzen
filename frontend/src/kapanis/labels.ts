import type { ClosingGap, ClosingItem, ClosingPerson, LaterChange } from "../api/closings";
import type { PayNotice } from "../api/pay";
import type { IssueKind, Month } from "../api/timesheets";
import { paths, type CardPart } from "../paths";
import type { IconName } from "../ui/Icon";

export type Screen = { text: string; to: (companyId: number, employeeId: number, month: Month, part?: CardPart) => string };

const card: Screen = { text: "Kartı aç", to: (companyId, id, _month, part) => paths.employee(companyId, id, part) };
const timesheet: Screen = { text: "Puantaja git", to: paths.employeeTimesheet };
const leaves: Screen = { text: "İzne git", to: paths.leaves };
const workPatterns: Screen = { text: "Düzene git", to: paths.workPatterns };

/**
 * Satırın kısa metni; ayrıntısı düzeltildiği ekranda yazar.
 * @property tally Üst alandaki sayımın sonu: `2 izin onay bekliyor`. Yalnız kapatmayı durduranlarda bulunur.
 * @property part İşin düzeldiği kart bölümü.
 */
type Job = { text: string; icon: IconName; screen?: Screen; part?: CardPart; tally?: string };

const issues: Record<IssueKind, Job> = {
  WorkPatternMissing: { text: "Çalışma düzeni girilmemiş", tally: "çalışma düzeni girilmemiş", icon: "week", screen: workPatterns },
  LeavePending: { text: "İzni onay bekliyor", tally: "izin onay bekliyor", icon: "sun", screen: leaves },
  LeaveUnreadable: { text: "İzin kaydı okunamıyor", tally: "izin kaydı okunamıyor", icon: "alert", screen: timesheet },
  EntryUnreadable: { text: "Eksik günün nedeni okunamıyor", tally: "puantaj kaydı okunamıyor", icon: "alert", screen: timesheet },
  EntryOverlapsLeave: { text: "Aynı güne hem izin hem puantaj yazılmış", tally: "puantaj kaydı izinle çakışıyor", icon: "grid", screen: timesheet },
  EntryOutsideEmployment: { text: "Puantaj kaydı çalışma döneminin dışında", tally: "puantaj kaydı dönemin dışında", icon: "grid", screen: timesheet },
  WorkDoesNotFitDay: { text: "Yazılan tatil çalışması güne uymuyor", tally: "tatil çalışması güne uymuyor", icon: "grid", screen: timesheet },
  MealDaysInTwoPeriods: { text: "Yemek gününün hangi döneme ait olduğu belirsiz", tally: "yemek kaydının dönemi belirsiz", icon: "grid", screen: timesheet },
  PartTimePremiumDays: { text: "Kısmi süreli, prim gününü müşavir bulur", icon: "clock", screen: timesheet },
  MealDaysExceedWorkedDays: { text: "Yemek günü çalışılan günden çok", icon: "grid", screen: timesheet },
  DailyLimitExceeded: { text: "Günlük çalışma 11 saati aşıyor", icon: "clock", screen: timesheet },
  ExtraHoursAboveWeeklyLimit: { text: "Haftada 45 saati aşan kısım fazla çalışma yazılmalı", icon: "clock", screen: timesheet },
  OvertimeOnRestDay: { text: "Tatil gününe fazla çalışma yazılmış", icon: "clock", screen: timesheet },
  YearlyOvertimeExceeded: { text: "Fazla çalışma yılda 270 saati aştı", icon: "clock", screen: timesheet },
};

const notices: Record<PayNotice, Job> = {
  WageMissing: { text: "Ücreti girilmemiş", icon: "cash", screen: card, part: "ucret" },
  WageUnreadable: { text: "Ücret kaydı okunamıyor", icon: "cash", screen: card, part: "ucret" },
  PartTimeHoursMissing: { text: "Aylık çalışma saati yazılmamış, saat ücreti bulunamıyor", icon: "tune", screen: card, part: "hesap-kurallari" },
  MonthlyHoursAboveSchedule: { text: "Saat ücreti düşük çıkıyor olabilir", icon: "tune", screen: timesheet },
  MonthlyHoursBelowSchedule: { text: "Saat ücreti yüksek çıkıyor", icon: "tune", screen: card, part: "hesap-kurallari" },
  RestWorkBeyondDay: { text: "Tatilde günlük süre aşılmış, aşan saat hesapta yok", icon: "clock", screen: timesheet },
  MealDaysUnknown: { text: "Yemek tutarı hesaplanamadı", icon: "cash", screen: timesheet },
  EmployeeRuleLapsed: { text: "Önceki dönemin hesap kuralı artık sayılmıyor", icon: "tune", screen: card, part: "hesap-kurallari" },
};

const gaps: Record<ClosingGap, Job> = {
  MonthNotFinished: { text: "Son günü geçince kapatılabilir", icon: "clock" },
  NobodyWorked: { text: "Bu ay çalışan personel yok", icon: "team", screen: { text: "Personele git", to: paths.employees } },
  WageUnreadable: { text: "Ücret kaydı okunamıyor", tally: "ücret kaydı okunamıyor", icon: "cash", screen: card, part: "ucret" },
  StatusUnreadable: { text: "Sigorta ve vergi durumu okunamıyor", tally: "sigorta durumu okunamıyor", icon: "shield", screen: card, part: "sigorta-vergi" },
  CardUnreadable: { text: "Ayrılış nedeni okunamıyor", tally: "ayrılış nedeni okunamıyor", icon: "personOut", screen: card },
  WageMissing: { text: "Ücreti girilmemiş", icon: "cash", screen: card, part: "ucret" },
  InsuranceMissing: { text: "Sigorta durumu girilmemiş", icon: "shield", screen: card, part: "sigorta-vergi" },
  TerminationReasonMissing: { text: "Ayrılış nedeni seçilmemiş", icon: "personOut", screen: card },
  RequiredDocuments: { text: "belgesi eksik ya da dolmuş", icon: "missing", screen: card },
};

export const jobOf = ({ issue, notice, gap }: ClosingItem): Job => {
  if (issue) return issues[issue];
  return notice ? notices[notice] : gaps[gap!];
};

export const describeJob = (item: ClosingItem) => (item.count === null ? jobOf(item).text : `${item.count} ${jobOf(item).text}`);

export const nameOf = ({ firstName, lastName }: ClosingPerson) => `${firstName} ${lastName}`;

export const laterChanges: Record<LaterChange, string> = {
  EmployeeAdded: "Kapanıştan sonra eklendi, bu ayda yok",
  HireDateChanged: "İşe giriş tarihi değişti, bu ayda eskisi duruyor",
  TerminationReasonChanged: "Ayrılış nedeni değişti, bu ayda eskisi duruyor",
  WorkTypeChanged: "Çalışma şekli değişti, bu ay eskisiyle hesaplandı",
};
