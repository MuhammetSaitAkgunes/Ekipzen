import type { ClosingGap, ClosingItem, LaterChange, MonthState } from "../api/closings";
import type { PayNotice } from "../api/pay";
import type { IssueKind, Month } from "../api/timesheets";
import { notices } from "../hesap/labels";
import { paths } from "../paths";
import { describeIssue, solvedIn } from "../puantaj/labels";
import { formatDate } from "../ui/dates";

type Tone = "neutral" | "success" | "warning";

export const states: Record<MonthState, { name: string; tone: Tone }> = {
  NotFinished: { name: "Ay bitmedi", tone: "neutral" },
  Open: { name: "Açık", tone: "neutral" },
  Reopened: { name: "Geri açıldı", tone: "warning" },
  Closed: { name: "Kapalı", tone: "success" },
};

type Screen = { text: string; to: (companyId: number, employeeId: number, month: Month) => string };

const person: Screen = { text: "Kişinin sayfasını aç", to: paths.employee };
const timesheet: Screen = { text: "Puantajını aç", to: paths.employeeTimesheet };
const leaves: Screen = { text: "İzinleri aç", to: paths.leaves };
const workPatterns: Screen = { text: "Çalışma düzenini aç", to: paths.workPatterns };

const gaps: Record<ClosingGap, { text: string; screen?: Screen }> = {
  MonthNotFinished: { text: "Ay daha bitmedi. Son günü geçince kapatılabilir." },
  NobodyWorked: { text: "Bu ay çalışan personel yok.", screen: { text: "Personeli aç", to: paths.employees } },
  WageUnreadable: { text: "Ücret kaydı okunamıyor. Yeniden yazın.", screen: person },
  StatusUnreadable: { text: "Sigorta ve vergi durumu okunamıyor. Yeniden yazın.", screen: person },
  CardUnreadable: { text: "Ayrılış nedeni okunamıyor. Yeniden seçin.", screen: person },
  WageMissing: { text: "Bu ay geçerli ücreti girilmemiş. Böyle kapanırsa bordrosu hesaplanamaz.", screen: person },
  InsuranceMissing: { text: "Bu ay geçerli sigorta durumu girilmemiş.", screen: person },
  TerminationReasonMissing: { text: "Bu ay ayrılmış, ayrılış nedeni seçilmemiş.", screen: person },
  RequiredDocuments: { text: "Zorunlu belgesi eksik ya da süresi dolmuş.", screen: person },
};

const ofIssue = (kind: IssueKind, date: string | null) => {
  const solved = solvedIn[kind];
  return { text: describeIssue({ kind, date }), screen: solved ? { leaves, workPatterns }[solved] : timesheet };
};

const ofNotice = (notice: PayNotice) => ({ text: notices[notice].text, screen: notices[notice].solvedOnCard ? person : timesheet });

const withPeriod = (text: string, date: string | null) => (date ? `${formatDate(date)} girişli dönem: ${text}` : text);

/** Satırın metni ve düzeltildiği ekran. */
export const describeItem = ({ issue, notice, gap, date, count }: ClosingItem): { text: string; screen?: Screen } => {
  if (issue) return ofIssue(issue, date);
  const { text, screen } = notice ? ofNotice(notice) : gaps[gap!];
  return { text: count === null ? withPeriod(text, date) : `${text} (${count} belge)`, screen };
};

export const laterChanges: Record<LaterChange, string> = {
  EmployeeAdded: "kapanıştan sonra eklendi, kapanan ayda yok.",
  HireDateChanged: "işe giriş tarihi değişti, kapanan ayda eskisi duruyor.",
  TerminationReasonChanged: "ayrılış nedeni değişti, kapanan ayda eskisi duruyor.",
  WorkTypeChanged: "çalışma şekli değişti, kapanan ay eskisiyle hesaplandı.",
};
