import { useQuery, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { Role } from "./companies";
import type { LeaveOwner } from "./leaves";
import type { PayNotice } from "./pay";
import { reloadTimesheets, type IssueKind, type Month } from "./timesheets";

/** `Reopened`: kapatılmış, sonra geri açılmış; yeniden onaylanması gerekir. */
export type MonthState = "NotFinished" | "Open" | "Reopened" | "Closed";
/** @property month 1-12 */
export type YearMonth = { month: number; state: MonthState; closedAtUtc: string | null; closedBy: string | null };

export type ClosingGap =
  | "MonthNotFinished" | "NobodyWorked" | "WageUnreadable" | "StatusUnreadable" | "CardUnreadable"
  | "WageMissing" | "InsuranceMissing" | "TerminationReasonMissing" | "RequiredDocuments";

export type ClosingPerson = { id: number; firstName: string; lastName: string };

/**
 * Kontrol listesinin bir satırı; `issue`, `notice` ve `gap`ten biri doludur.
 * @property person Bütün firmayı ilgilendiren satırda `null`.
 * @property date Sorunun günü; eksik ücret ve durumda, o ay iki dönemi olan kişinin hangi dönemi.
 * @property isBlocker Bu dururken ay kapatılamaz.
 */
export type ClosingItem = {
  person: ClosingPerson | null; issue: IssueKind | null; notice: PayNotice | null; gap: ClosingGap | null;
  date: string | null; count: number | null; isBlocker: boolean;
};

export type LaterChange = "EmployeeAdded" | "HireDateChanged" | "TerminationReasonChanged" | "WorkTypeChanged";

export type ClosingRecord = {
  id: number; closedAtUtc: string; closedBy: string; people: number;
  reopening: { atUtc: string; by: string; role: Role; reason: string } | null;
};

/** @property fingerprint Kapatma isteğiyle geri gider: onaylanan, ekranda görülen sayılardır. Ay kapatılamıyorsa `null`. */
export type MonthClosing = {
  state: MonthState; people: number; fingerprint: string | null; items: ClosingItem[];
  movements: { person: ClosingPerson; hiredOn: string | null; leftOn: string | null }[];
  laterChanges: { person: ClosingPerson; change: LaterChange }[];
  history: ClosingRecord[];
};

const root = (companyId: number) => `/firmalar/${companyId}/ay-kapanislari`;
const monthRoot = (companyId: number, month: Month) => `${root(companyId)}/${month}-01`;
const allKey = (companyId: number) => ["closings", companyId];

export const useYearClosings = (companyId: number, year: string) =>
  useQuery({
    queryKey: [...allKey(companyId), year],
    queryFn: ({ signal }) => apiFetch<YearMonth[]>(`${root(companyId)}?year=${year}`, { signal }),
    staleTime: 0,
  });

export const useMonthClosing = (companyId: number, month: Month) =>
  useQuery({
    queryKey: [...allKey(companyId), month],
    queryFn: ({ signal }) => apiFetch<MonthClosing>(monthRoot(companyId, month), { signal }),
    // Listedeki her satır başka bir ekranda düzelir; dönünce yeniden okunmalı.
    staleTime: 0,
  });

/** Kişinin çalıştığı ama kapanıştan sonra eklendiği için donmuş kaydında olmadığı ayların ilk günleri. */
export const useLeftOutMonths = ({ companyId, employeeId }: LeaveOwner) =>
  useQuery({
    queryKey: [...allKey(companyId), "left-out", employeeId],
    queryFn: ({ signal }) => apiFetch<string[]>(`/firmalar/${companyId}/personel/${employeeId}/disinda-kaldigi-aylar`, { signal }),
    staleTime: 0,
  });

/** @param requestId Onay başına bir kez üretilir. */
export const closeMonth = (companyId: number, month: Month, requestId: string, fingerprint: string) =>
  apiFetch<void>(`${monthRoot(companyId, month)}/kapat`, { method: "POST", body: { requestId, fingerprint } });

export const reopenMonth = (companyId: number, month: Month, closingId: number, reason: string) =>
  apiFetch<void>(`${monthRoot(companyId, month)}/geri-ac`, { method: "POST", body: { closingId, reason } });

/** Ay kapanınca ya da açılınca puantaj da öteki kaynaktan okunur. */
export const reloadClosings = (client: QueryClient, companyId: number) =>
  Promise.all([client.invalidateQueries({ queryKey: allKey(companyId) }), reloadTimesheets(client, companyId)]);
