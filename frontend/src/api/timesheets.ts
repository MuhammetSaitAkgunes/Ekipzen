import { useQuery, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { reloadLeaves, type LeaveOwner, type LeaveRequest } from "./leaves";

export type DayKind =
  | "OutsideEmployment" | "Unknown" | "Work" | "HalfHoliday" | "Holiday" | "WeeklyRest" | "Off" | "AnnualLeave" | "PaidLeave" | "Missing";

export type EntryKind = "Absence" | "Overtime" | "ExtraHours" | "RestDayWork" | "HolidayWork" | "MealDays";

export type IssueKind =
  | "WorkPatternMissing" | "LeavePending" | "LeaveUnreadable" | "EntryUnreadable" | "EntryOverlapsLeave" | "EntryOutsideEmployment"
  | "WorkDoesNotFitDay" | "MealDaysInTwoPeriods" | "PartTimePremiumDays" | "MealDaysExceedWorkedDays" | "DailyLimitExceeded" | "ExtraHoursAboveWeeklyLimit"
  | "OvertimeOnRestDay" | "YearlyOvertimeExceeded";

/** @property reason Eksik günün nedeni, adıyla. @property workedMinutes Düzenin dışında yazılan çalışma. */
export type TimesheetDay = { date: string; kind: DayKind; holiday: string | null; leave: string | null; reason: string | null; workedMinutes: number };

export type MissingReason = { code: string; name: string };

/** Güvenle bulunamayan sayı `null` gelir. */
export type TimesheetTotals = {
  premiumDays: number | null;
  workedDays: number | null;
  mealDays: number | null;
  mealDaysEntered: boolean;
  weeklyRestDays: number;
  offDays: number;
  holidayDays: number;
  annualLeaveDays: number;
  otherPaidLeaveDays: number;
  missingDays: number;
  missingByReason: { reason: MissingReason | null; days: number }[];
  overtimeMinutes: number;
  extraHoursMinutes: number;
  restDayWorkDays: number;
  restDayWorkMinutes: number;
  holidayWorkDays: number;
  holidayWorkMinutes: number;
};

/** @property isUnclear Düzelmeden ay kesinleşmiş sayılamaz; değilse yalnız uyarıdır. */
export type TimesheetIssue = { kind: IssueKind; isUnclear: boolean; date: string | null; entryId: number | null };

/** Boş alan `null` gelir ve gider. */
export type EntryDetails = {
  kind: EntryKind;
  startDate: string | null;
  endDate: string | null;
  minutes: number | null;
  mealDays: number | null;
  reason: string | null;
  note: string | null;
};

/** @property version Geri alırken ve düzeltirken geri gönderilir. */
export type TimesheetEntry = { id: number; version: string; entry: EntryDetails; unreadable: boolean };

/** Firmanın ayında bir satır; kayıtlar ve izinler yalnız kişinin kendi ayında gelir. */
export type TimesheetRow = Pick<EmployeeTimesheet, "employeeId" | "firstName" | "lastName" | "days" | "totals" | "issues">;

/** Ay kapalıysa: kim ne zaman kapattı. Sayılar donmuş kayıttandır, aya yeni kayıt yazılamaz. */
export type TimesheetClosing = { closedAtUtc: string; closedBy: string };

/** @property isLeftOut Kapanıştan sonra eklendiği için donmuş ayda yok. @property leaves Aya değen bekleyen ve onaylı izinler; istirahat raporu da buradadır. */
export type EmployeeTimesheet = {
  employeeId: number;
  firstName: string;
  lastName: string;
  days: TimesheetDay[];
  totals: TimesheetTotals;
  issues: TimesheetIssue[];
  entries: TimesheetEntry[];
  leaves: LeaveRequest[];
  closing: TimesheetClosing | null;
  isLeftOut: boolean;
};

/** @property unclear Bütün firmada ayı belirsiz kalan kişi sayısı. */
export type CompanyTimesheet = {
  year: number;
  month: number;
  unclear: number;
  people: { items: TimesheetRow[]; total: number; page: number; pageSize: number };
  closing: TimesheetClosing | null;
};

/** `2026-11` */
export type Month = string;

export const monthQuery = (month: Month) => `year=${Number(month.slice(0, 4))}&month=${Number(month.slice(5))}`;
const companyRoot = (companyId: number) => `/firmalar/${companyId}`;
const employeeRoot = ({ companyId, employeeId }: LeaveOwner) => `${companyRoot(companyId)}/personel/${employeeId}`;
const monthsKey = (companyId: number) => ["timesheets", companyId];
/** Kişinin ayına bağlı bütün sorgular bununla başlar. */
export const employeeMonthKey = ({ companyId, employeeId }: LeaveOwner, month: Month) => [...monthsKey(companyId), month, "employee", employeeId];

export const useCompanyTimesheet = (companyId: number, month: Month, onlyUnclear: boolean, page: number) =>
  useQuery({
    queryKey: [...monthsKey(companyId), month, onlyUnclear, page],
    queryFn: ({ signal }) =>
      apiFetch<CompanyTimesheet>(`${companyRoot(companyId)}/puantaj?${monthQuery(month)}&onlyUnclear=${onlyUnclear}&page=${page}`, { signal }),
    // İzin ve personel başka ekranlarda değişir; ay her açılışta yeniden hesaplanmalı.
    staleTime: 0,
  });

export const useEmployeeTimesheet = (owner: LeaveOwner, month: Month) =>
  useQuery({
    queryKey: employeeMonthKey(owner, month),
    queryFn: ({ signal }) => apiFetch<EmployeeTimesheet>(`${employeeRoot(owner)}/puantaj?${monthQuery(month)}`, { signal }),
    staleTime: 0,
  });

export const useMissingReasons = (companyId: number) =>
  useQuery({
    queryKey: ["missing-reasons", companyId],
    queryFn: ({ signal }) => apiFetch<MissingReason[]>(`${companyRoot(companyId)}/eksik-gun-nedenleri`, { signal }),
    staleTime: Infinity,
  });

/** @param requestId Form başına bir kez üretilir. @param replaced Düzeltmede yerine geçilen kayıt. */
export const addEntry = (owner: LeaveOwner, requestId: string, entry: EntryDetails, replaced?: TimesheetEntry) =>
  apiFetch<TimesheetEntry>(`${employeeRoot(owner)}/puantaj-kayitlari`, {
    method: "POST",
    body: { requestId, entry, replaced: replaced ? { id: replaced.id, version: replaced.version } : null },
  });

export const withdrawEntry = (owner: LeaveOwner, { id, version }: TimesheetEntry) =>
  apiFetch<void>(`${employeeRoot(owner)}/puantaj-kayitlari/${id}/geri-al`, { method: "POST", body: { version } });

/** Rapor onaylı izin olarak yazılır. @param requestId Form başına bir kez üretilir. */
export const addSickReport = (owner: LeaveOwner, requestId: string, startDate: string | null, endDate: string | null) =>
  apiFetch<unknown>(`${employeeRoot(owner)}/raporlar`, { method: "POST", body: { requestId, startDate, endDate } });

/** İstisna ya da rapor yazılınca: ay da, raporun göründüğü izin ekranları da yeniden okunur. */
export const reloadTimesheets = (client: QueryClient, companyId: number) =>
  Promise.all([client.invalidateQueries({ queryKey: monthsKey(companyId) }), reloadLeaves(client, companyId)]);
