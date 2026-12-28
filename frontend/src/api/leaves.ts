import { keepPreviousData, useQuery, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";

export type Weekday = "Monday" | "Tuesday" | "Wednesday" | "Thursday" | "Friday" | "Saturday" | "Sunday";
export type DayKind = "Work" | "WeeklyRest" | "Off";
/** @property minutes Ara dinlenmesi hariç çalışma süresi. */
export type WorkDay = { day: Weekday; kind: DayKind; minutes: number };
/** @property effectiveFrom Düzenin geçerli olduğu ilk gün. */
export type WorkPattern = { effectiveFrom: string; version: string; days: WorkDay[] };
export type PublicHoliday = { date: string; name: string; isHalfDay: boolean };

export type LeaveType = { code: string; name: string; pay: "Employer" | "SocialSecurity" | "Unpaid"; isAnnual: boolean };
export type LeaveStatus = "Pending" | "Approved" | "Rejected" | "Cancelled";
/** @property endDate İznin son günü, dahil. */
export type LeaveDetails = { type: string | null; startDate: string; endDate: string; note: string | null };

/**
 * @property days Onaylandıysa düşülen, bekliyorsa düşülecek gün; sayılamıyorsa `null`.
 * @property legalLimit Kanundaki süre, takvim günü. Aşılması engellenmez, uyarılır.
 * @property reason Reddin ya da iptalin gerekçesi; firma içindir, çalışan görmez.
 * @property messageToEmployee Çalışanın kendi ekranında okuduğu açıklama.
 * @property requestedByEmployee Çalışan kendi girişinden istedi.
 */
export type LeaveRequest = {
  id: number; version: string; leave: LeaveDetails; status: LeaveStatus; days: number | null; legalLimit: number | null; reason: string | null;
  messageToEmployee: string | null; requestedByEmployee: boolean; unreadable: boolean;
};

export type MovementKind = "Opening" | "Adjustment" | "Usage" | "UsageReversal";
/** @property kind `null` ise satır, tamamlanan hizmet yılının kazandırdığı izindir. */
export type LeaveEntry = {
  date: string; kind: MovementKind | null; days: number; balance: number; serviceYear: number | null; leaveRequestId: number | null; note: string | null;
};
/** @property lacksOpening Kayıttan önceki yılların kullanımı bilinmiyor; bakiye yüksek görünebilir. */
export type LeaveAccount = { start: string; end: string | null; available: number; lacksOpening: boolean; entries: LeaveEntry[] };
export type EmployeeLeaves = { accounts: LeaveAccount[]; requests: LeaveRequest[] };

type Page<T> = { items: T[]; total: number; page: number; pageSize: number };
export type CompanyLeave = { employeeId: number; firstName: string; lastName: string; request: LeaveRequest };
export type LeaveBalance = {
  employeeId: number; firstName: string; lastName: string; hireDate: string; available: number; pendingDays: number; lacksOpening: boolean;
};

/** Personel numarası yoksa firmanın kendisi. */
export type PatternOwner = { companyId: number; employeeId?: number };
export type LeaveOwner = { companyId: number; employeeId: number };

const company = (companyId: number) => `/firmalar/${companyId}`;
const employee = ({ companyId, employeeId }: LeaveOwner) => `${company(companyId)}/personel/${employeeId}`;
const patterns = ({ companyId, employeeId }: PatternOwner) =>
  `${employeeId === undefined ? company(companyId) : employee({ companyId, employeeId })}/calisma-duzeni`;
const requestPath = (owner: LeaveOwner, { id }: LeaveRequest) => `${employee(owner)}/izinler/${id}`;
const allKey = (companyId: number) => ["leaves", companyId];

export const useWorkPatterns = (owner: PatternOwner) =>
  useQuery({
    queryKey: [...allKey(owner.companyId), "patterns", owner.employeeId ?? null],
    queryFn: ({ signal }) => apiFetch<WorkPattern[]>(patterns(owner), { signal }),
  });

/** @param version Düzeltirken okunan düzeninki; yeni düzende `null`. */
export const saveWorkPattern = (owner: PatternOwner, effectiveFrom: string, version: string | null, days: WorkDay[]) =>
  apiFetch<WorkPattern>(`${patterns(owner)}/${effectiveFrom}`, { method: "PUT", body: { version, days } });

export const deleteWorkPattern = (owner: PatternOwner, effectiveFrom: string) =>
  apiFetch<void>(`${patterns(owner)}/${effectiveFrom}`, { method: "DELETE" });

export const useHolidays = (companyId: number, year: number) =>
  useQuery({
    queryKey: ["holidays", year],
    queryFn: ({ signal }) => apiFetch<PublicHoliday[]>(`${company(companyId)}/resmi-tatiller?yil=${year}`, { signal }),
    staleTime: Infinity,
  });

export const useLeaveTypes = (companyId: number) =>
  useQuery({
    queryKey: ["leave-types"],
    queryFn: ({ signal }) => apiFetch<LeaveType[]>(`${company(companyId)}/izin-turleri`, { signal }),
    staleTime: Infinity,
  });

export const useEmployeeLeaves = (owner: LeaveOwner) =>
  useQuery({
    queryKey: [...allKey(owner.companyId), "employee", owner.employeeId],
    queryFn: ({ signal }) => apiFetch<EmployeeLeaves>(`${employee(owner)}/izinler`, { signal }),
  });

export const useCompanyLeaves = (companyId: number, status: LeaveStatus | null, page: number) =>
  useQuery({
    queryKey: [...allKey(companyId), "list", status, page],
    queryFn: ({ signal }) => apiFetch<Page<CompanyLeave>>(`${company(companyId)}/izinler?page=${page}${status ? `&status=${status}` : ""}`, { signal }),
    placeholderData: keepPreviousData,
  });

export const useLeaveBalances = (companyId: number, page: number) =>
  useQuery({
    queryKey: [...allKey(companyId), "balances", page],
    queryFn: ({ signal }) => apiFetch<Page<LeaveBalance>>(`${company(companyId)}/izin-bakiyeleri?page=${page}`, { signal }),
    placeholderData: keepPreviousData,
  });

/** @param requestId Form başına bir kez üretilir; yinelenen gönderim ikinci bir kayıt açmaz. */
export const createLeave = (owner: LeaveOwner, requestId: string, leave: Record<keyof LeaveDetails, string | null>) =>
  apiFetch<LeaveRequest>(`${employee(owner)}/izinler`, { method: "POST", body: { requestId, leave } });

/** @param allowOverdraft Kişi bakiyenin eksiye düşeceğini gördü ve kabul etti. */
export const approveLeave = (owner: LeaveOwner, request: LeaveRequest, allowOverdraft: boolean) =>
  apiFetch<LeaveRequest>(`${requestPath(owner, request)}/onay`, { method: "POST", body: { version: request.version, allowOverdraft } });

/** @param messageToEmployee Çalışanın okuyacağı açıklama; `reason` firma içinde kalır. */
export const closeLeave = (owner: LeaveOwner, request: LeaveRequest, action: "ret" | "iptal", reason: string, messageToEmployee = "") =>
  apiFetch<LeaveRequest>(`${requestPath(owner, request)}/${action}`, {
    method: "POST",
    body: { version: request.version, reason: reason || null, messageToEmployee: messageToEmployee || undefined },
  });

/** @param requestId Form başına bir kez üretilir. */
export const adjustBalance = (
  owner: LeaveOwner, requestId: string, movement: { kind: MovementKind; date: string | null; days: number | null; note: string | null },
) => apiFetch<EmployeeLeaves>(`${employee(owner)}/izin-hareketleri`, { method: "POST", body: { requestId, movement } });

/** İzin, bakiye ve düzen birbirine bağlıdır; biri değişince hepsi yeniden okunur. */
export const reloadLeaves = (client: QueryClient, companyId: number) => client.invalidateQueries({ queryKey: allKey(companyId) });
