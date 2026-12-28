import { keepPreviousData, useQuery, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";

export type DayKind =
  | "OutsideEmployment" | "Unknown" | "Work" | "HalfHoliday" | "Holiday" | "WeeklyRest" | "Off" | "AnnualLeave" | "PaidLeave" | "Missing";

export type EntryKind = "Absence" | "Overtime" | "ExtraHours" | "RestDayWork" | "HolidayWork" | "MealDays";

export type IssueKind =
  | "WorkPatternMissing" | "LeavePending" | "LeaveUnreadable" | "EntryUnreadable" | "EntryOverlapsLeave" | "EntryOutsideEmployment"
  | "WorkDoesNotFitDay" | "PartTimePremiumDays" | "MealDaysExceedWorkedDays" | "DailyLimitExceeded" | "ExtraHoursAboveWeeklyLimit"
  | "YearlyOvertimeExceeded";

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

/** Aya değen bekleyen ya da onaylı izin; istirahat raporu da böyledir. */
export type MonthLeave = {
  id: number;
  version: string;
  leave: { type: string | null; startDate: string; endDate: string };
  status: "Pending" | "Approved";
  unreadable: boolean;
};

export type EmployeeTimesheet = {
  employeeId: number;
  firstName: string;
  lastName: string;
  days: TimesheetDay[];
  totals: TimesheetTotals;
  issues: TimesheetIssue[];
  entries: TimesheetEntry[];
  leaves: MonthLeave[];
};

/** @property unclear Bütün firmada ayı belirsiz kalan kişi sayısı. */
export type CompanyTimesheet = {
  year: number;
  month: number;
  unclear: number;
  people: { items: EmployeeTimesheet[]; total: number; page: number; pageSize: number };
};

/** `2026-11` */
export type Month = string;
type Owner = { companyId: number; employeeId: number };

const monthQuery = (month: Month) => `year=${Number(month.slice(0, 4))}&month=${Number(month.slice(5))}`;
const companyRoot = (companyId: number) => `/firmalar/${companyId}`;
const employeeRoot = ({ companyId, employeeId }: Owner) => `${companyRoot(companyId)}/personel/${employeeId}`;
const monthsKey = (companyId: number) => ["timesheets", companyId];

export const useCompanyTimesheet = (companyId: number, month: Month, onlyUnclear: boolean, page: number) =>
  useQuery({
    queryKey: [...monthsKey(companyId), month, onlyUnclear, page],
    queryFn: ({ signal }) =>
      apiFetch<CompanyTimesheet>(`${companyRoot(companyId)}/puantaj?${monthQuery(month)}&onlyUnclear=${onlyUnclear}&page=${page}`, { signal }),
    placeholderData: keepPreviousData,
    // İzin ve personel başka ekranlarda değişir; ay her açılışta yeniden hesaplanmalı.
    staleTime: 0,
  });

export const useEmployeeTimesheet = (owner: Owner, month: Month) =>
  useQuery({
    queryKey: [...monthsKey(owner.companyId), month, "employee", owner.employeeId],
    queryFn: ({ signal }) => apiFetch<EmployeeTimesheet>(`${employeeRoot(owner)}/puantaj?${monthQuery(month)}`, { signal }),
    staleTime: 0,
  });

export const useMissingReasons = (companyId: number) =>
  useQuery({
    queryKey: ["missing-reasons", companyId],
    queryFn: ({ signal }) => apiFetch<MissingReason[]>(`${companyRoot(companyId)}/eksik-gun-nedenleri`, { signal }),
    staleTime: Infinity,
  });

export const useLeaveTypeNames = (companyId: number) =>
  useQuery({
    queryKey: ["leave-type-names", companyId],
    queryFn: ({ signal }) => apiFetch<MissingReason[]>(`${companyRoot(companyId)}/izin-turleri`, { signal }),
    staleTime: Infinity,
  });

/** @param requestId Form başına bir kez üretilir. @param replaced Düzeltmede yerine geçilen kayıt. */
export const addEntry = (owner: Owner, requestId: string, entry: EntryDetails, replaced?: TimesheetEntry) =>
  apiFetch<TimesheetEntry>(`${employeeRoot(owner)}/puantaj-kayitlari`, {
    method: "POST",
    body: { requestId, entry, replaced: replaced ? { id: replaced.id, version: replaced.version } : null },
  });

export const withdrawEntry = (owner: Owner, { id, version }: TimesheetEntry) =>
  apiFetch<void>(`${employeeRoot(owner)}/puantaj-kayitlari/${id}/geri-al`, { method: "POST", body: { version } });

/** Rapor onaylı izin olarak yazılır. @param requestId Form başına bir kez üretilir. */
export const addSickReport = (owner: Owner, requestId: string, startDate: string | null, endDate: string | null) =>
  apiFetch<unknown>(`${employeeRoot(owner)}/raporlar`, { method: "POST", body: { requestId, startDate, endDate } });

export const cancelLeave = (owner: Owner, { id, version }: MonthLeave) =>
  apiFetch<unknown>(`${employeeRoot(owner)}/izinler/${id}/iptal`, { method: "POST", body: { version, reason: null } });

/** Bir kayıt firmanın ayını, yıllık sınır yüzünden sonraki ayları da değiştirir. */
export const reloadTimesheets = (client: QueryClient, companyId: number) =>
  client.invalidateQueries({ queryKey: monthsKey(companyId) });
