import { useQuery, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { LeaveOwner } from "./leaves";
import { employeeMonthKey, monthQuery, type Month } from "./timesheets";

export type PayItem = "Overtime" | "ExtraHours" | "RestDayWork" | "HolidayWork" | "MonthlyHours" | "DailyMeal";
export type PayRateSource = "Law" | "Company" | "Employee";
/** Uygulanan değer ve nereden geldiği. */
export type AppliedRate = { item: PayItem; value: number; source: PayRateSource };

/** @property law Bugün kanundaki değer; kanunda yoksa `null`. @property limit Değerin kanundan hangi yöne ayrılamayacağı. */
export type PayItemInfo = {
  item: PayItem; limit: "None" | "AtLeast" | "AtMost"; law: number | null; sources: { title: string; url: string }[];
};

/** Bir günden sonraki kayda kadar geçerli şart. @property effectiveFrom Ayın ilk günü ya da kişinin yeniden işe giriş günü. @property isCurrent Bu ay geçerli olan. */
export type PayTerm = { effectiveFrom: string; version: string; isCurrent: boolean };
/** @property values Yalnız yazılan kalemler; ötekiler bir üstten (firma, kanun) gelir. */
export type PayRule = PayTerm & { values: { item: PayItem; value: number }[] };
/** Yeniden işe alınış. @property termsFrom Daha önce başlayan kayıt eski dönemindir. Ay ortasıysa kişi o ay çıkıp girmiştir. */
export type Rehire = { hiredOn: string; termsFrom: string };
/** @property applied Bu ay geçerli değerler. @property rehires En yenisi önce; firmada boş. */
export type PayRules = { applied: AppliedRate[]; rules: PayRule[]; rehires: Rehire[] };

export type WageBasis = "Net" | "Gross";
/** @property amount Kayıt okunamıyorsa `null`. */
export type Wage = PayTerm & { amount: number | null; basis: WageBasis };
/** İkisi de en yenisi önce. */
export type Wages = { rehires: Rehire[]; wages: Wage[] };

export type InsuranceStatus = "FullCoverage" | "SupportPremium" | "ApprenticeOrIntern" | "Other";
export type DisabilityDegree = "None" | "First" | "Second" | "Third";
/** Yazılmayan alan `null`. @property incentive Teşvikin kanun numarası; `00000` teşvik olmadığını söyler. */
export type PayrollStatusValues = {
  insurance: InsuranceStatus | null; incentive: string | null; disability: DisabilityDegree | null; appliesMinimumWageExemption: boolean | null;
};
/** @property values Kayıt okunamıyorsa `null`. */
export type PayrollStatus = PayTerm & { values: PayrollStatusValues | null };
/** İkisi de en yenisi önce. */
export type PayrollStatuses = { rehires: Rehire[]; statuses: PayrollStatus[] };

export type PayNotice =
  | "WageMissing" | "WageUnreadable" | "PartTimeHoursMissing" | "MonthlyHoursAboveSchedule" | "MonthlyHoursBelowSchedule"
  | "RestWorkBeyondDay" | "MealDaysUnknown" | "EmployeeRuleLapsed";

/** @property quantity Saat ya da gün; belirsizse `null`. @property amount Hesaplanamadıysa `null`. */
export type PayLine = { rate: AppliedRate; quantity: number | null; amount: number | null };

/**
 * Kişinin ayda çalıştığı bir dönem.
 * @property leftOn Son çalışma günü, bu ayın içindeyse.
 * @property monthlyHours Saat ücretinin böleni; saatle hesaplanan kalem yoksa `null`.
 * @property total Bir satırın tutarı bulunamadıysa `null`.
 */
export type PeriodPay = {
  hiredOn: string; leftOn: string | null;
  wage: { amount: number; basis: WageBasis } | null; monthlyHours: AppliedRate | null; lines: PayLine[]; total: number | null; notices: PayNotice[];
};

/** @property periods Kişi ay içinde çıkıp yeniden girdiyse ikidir; her birinin ücreti ve kuralı ayrıdır. */
export type EmployeePay = { periods: PeriodPay[] };

/** Personel numarası yoksa firmanın kendisi. */
export type RuleOwner = { companyId: number; employeeId?: number };

const company = (companyId: number) => `/firmalar/${companyId}`;
const employee = ({ companyId, employeeId }: LeaveOwner) => `${company(companyId)}/personel/${employeeId}`;
const rulesPath = ({ companyId, employeeId }: RuleOwner) =>
  `${employeeId === undefined ? company(companyId) : employee({ companyId, employeeId })}/hesap-kurallari`;
const wagesPath = (owner: LeaveOwner) => `${employee(owner)}/ucretler`;
const statusesPath = (owner: LeaveOwner) => `${employee(owner)}/sigorta-durumu`;
/** Ücrete ve bordroya ait her okuma bunun altındadır; biri yazılınca hepsi tazelenir. */
export const payKey = (companyId: number) => ["pay", companyId];

export const usePayItems = (companyId: number) =>
  useQuery({
    queryKey: ["pay-items", companyId],
    queryFn: ({ signal }) => apiFetch<PayItemInfo[]>(`${company(companyId)}/hesap-kalemleri`, { signal }),
    staleTime: Infinity,
  });

export const usePayRules = (owner: RuleOwner) =>
  useQuery({
    queryKey: [...payKey(owner.companyId), "rules", owner.employeeId ?? null],
    queryFn: ({ signal }) => apiFetch<PayRules>(rulesPath(owner), { signal }),
  });

export const useWages = (owner: LeaveOwner) =>
  useQuery({
    queryKey: [...payKey(owner.companyId), "wages", owner.employeeId],
    queryFn: ({ signal }) => apiFetch<Wages>(wagesPath(owner), { signal }),
  });

export const usePayrollStatuses = (owner: LeaveOwner) =>
  useQuery({
    queryKey: [...payKey(owner.companyId), "statuses", owner.employeeId],
    queryFn: ({ signal }) => apiFetch<PayrollStatuses>(statusesPath(owner), { signal }),
  });

/** Ay değişince ya da puantaja kayıt yazılınca puantajla birlikte yeniden okunur. */
export const useEmployeePay = (owner: LeaveOwner, month: Month) =>
  useQuery({
    queryKey: [...employeeMonthKey(owner, month), "pay"],
    queryFn: ({ signal }) => apiFetch<EmployeePay>(`${employee(owner)}/puantaj/hesap?${monthQuery(month)}`, { signal }),
    staleTime: 0,
  });

/** @param version Düzeltirken okunan kuralınki; yeni kuralda `null`. @param values Tutarlar metin gider, ondalık hatası olmaz. */
export const savePayRule = (owner: RuleOwner, effectiveFrom: string, version: string | null, values: { item: PayItem; value: string }[]) =>
  apiFetch<void>(`${rulesPath(owner)}/${effectiveFrom}`, { method: "PUT", body: { version, values } });

export const deletePayRule = (owner: RuleOwner, { effectiveFrom, version }: PayTerm) =>
  apiFetch<void>(`${rulesPath(owner)}/${effectiveFrom}/sil`, { method: "POST", body: { version } });

export const saveWage = (owner: LeaveOwner, effectiveFrom: string, version: string | null, amount: string, basis: WageBasis) =>
  apiFetch<void>(`${wagesPath(owner)}/${effectiveFrom}`, { method: "PUT", body: { version, amount, basis } });

export const deleteWage = (owner: LeaveOwner, { effectiveFrom, version }: PayTerm) =>
  apiFetch<void>(`${wagesPath(owner)}/${effectiveFrom}/sil`, { method: "POST", body: { version } });

export const savePayrollStatus = (owner: LeaveOwner, effectiveFrom: string, version: string | null, values: PayrollStatusValues) =>
  apiFetch<void>(`${statusesPath(owner)}/${effectiveFrom}`, { method: "PUT", body: { version, values } });

export const deletePayrollStatus = (owner: LeaveOwner, { effectiveFrom, version }: PayTerm) =>
  apiFetch<void>(`${statusesPath(owner)}/${effectiveFrom}/sil`, { method: "POST", body: { version } });

/** Firmanın kuralı değişince kişinin geçerli değerleri de değişir. */
export const reloadPay = (client: QueryClient, companyId: number) => client.invalidateQueries({ queryKey: payKey(companyId) });
