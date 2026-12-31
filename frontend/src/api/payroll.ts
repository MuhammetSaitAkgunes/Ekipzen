import { useQuery } from "@tanstack/react-query";
import { apiDownload, apiFetch } from "./client";
import { payKey, type PayTerm, type WageBasis } from "./pay";
import type { Month } from "./timesheets";

/** `MonthOpen`: ay kapanmadı. `Draft`: hesaplandı, müşavir onaylamadı. `Approved`: dondu, çalışan kendininkini görür. */
export type PayrollState = "MonthOpen" | "Draft" | "Approved";
export type ComparisonState = "NotEntered" | "Matches" | "Differs" | "NotCalculated";
export type PayslipNotice = "EarlierEmployerNotEntered" | "EnteredTaxBasesNotUsed" | "GarnishmentClosedSince" | "PremiumCarryUnknown" | "BasesOutdated";
export type PayrollWarning = "MealDaysExceedWorkedDays" | "WorkedDaysMissing";
export type TaxBaseSource = "YearStart" | "StartedHere" | "EarlierPayroll" | "Entered" | "ExternalStatement";
export type MealPayment = "Cash" | "Card";
export type EmployerDiscount = "None" | "General" | "Manufacturing";
export type EarningKind = "Wage" | "Overtime" | "ExtraHours" | "RestDayWork" | "HolidayWork" | "Bonus" | "Transport" | "Other" | "Meal";
export type StatementLine =
  | "GrossPay" | "PremiumBase" | "EmployeePremium" | "EmployeeUnemployment" | "TaxBase" | "CumulativeTaxBase" | "IncomeTaxExemption"
  | "IncomeTax" | "StampTaxExemption" | "StampTax" | "NetPay" | "Garnishments" | "OtherDeductions" | "AmountPayable"
  | "EmployerPremium" | "EmployerUnemployment" | "EmployerPremiumAndUnemployment";

export type Earning = { kind: EarningKind; amount: number };
export type PayrollSettings = { effectiveFrom: string; version: string; mealPayment: MealPayment; employerDiscount: EmployerDiscount };

/** @property grossPay Bu ve sonraki iki tutar, hesaplanamadıysa `null`; nedeni `refusals`ta. @property differences Tutmayan kalem sayısı. */
export type PayrollPerson = {
  employeeId: number; firstName: string; lastName: string; hiredOn: string; grossPay: number | null; netPay: number | null;
  amountPayable: number | null; refusals: string[]; notices: PayslipNotice[]; warnings: PayrollWarning[]; comparison: ComparisonState;
  differences: number;
};

/** @property isInForce Ay geri açıldıysa, geri alınmamış onay da geçersizdir. */
export type PayrollApproval = {
  id: number; approvedAtUtc: string; approvedBy: string; isInForce: boolean; withdrawal: { atUtc: string; by: string; reason: string } | null;
};

/**
 * @property unsupportedMonth Ay hiç kimse için hesaplanamıyorsa nedeni.
 * @property fingerprint Onay isteğiyle geri gider: onaylanan, ekranda görülen bordrodur. Onaylanacak bir şey yoksa `null`.
 * @property hasOpenItems Hesaplanamayan, karşılaştırılmamış ya da farklı çıkan biri var; onay bekleyen ayda önceki ayların eski haline dayanan da sayılır.
 * @property hasLostBasis Birinin vergi matrahı ya da icra toplamı önceki ayların bugünkü haline uymuyor.
 */
export type PayrollMonth = {
  state: PayrollState; unsupportedMonth: string | null; settings: PayrollSettings | null; fingerprint: string | null; hasOpenItems: boolean;
  hasLostBasis: boolean; people: PayrollPerson[]; history: PayrollApproval[];
};

export type PayslipAmounts = Record<
  | "premiumDays" | "grossPay" | "premiumExemptMeal" | "premiumBase" | "employeePremium" | "employeeUnemployment" | "taxExemptMeal"
  | "disabilityDeduction" | "taxBase" | "cumulativeTaxBase" | "calculatedIncomeTax" | "incomeTaxExemption" | "incomeTax"
  | "stampTaxExemption" | "stampTax" | "netPay" | "garnishmentTotal" | "otherDeductions" | "amountPayable" | "employerPremium"
  | "employerPremiumDiscount" | "employerUnemployment" | "employerCost", number
> & { workedDays: number | null; earnings: Earning[] };

export type PayslipGarnishment = {
  garnishmentId: number; state: "Deducted" | "Waiting" | "Suspended" | "PaidOff"; currentAlimony: number; towardDebt: number; paidBefore: number;
};
export type ComparisonLine = { line: StatementLine; calculated: number; external: number | null; differs: boolean };

export type Payslip = {
  hiredOn: string; leftOn: string | null; refusals: string[]; notices: PayslipNotice[]; warnings: PayrollWarning[]; basis: WageBasis | null;
  taxBasesFrom: TaxBaseSource | null; appliesMinimumWageExemption: boolean | null; amounts: PayslipAmounts | null; garnishments: PayslipGarnishment[]; comparison: ComparisonLine[];
};

type EntryAmount = "bonus" | "transportAllowance" | "otherEarnings" | "otherDeductions";
type EntryBase = "taxBaseBefore" | "minimumWageTaxBaseBefore";
/**
 * Yazılmayan tutar sıfırdır; yazılmayan matrah ve icra toplamı bilinmiyor demektir.
 * @property taxBasesFromStatement İki matrahı müşavirin dökümü doldurdu, kişi değiştirmedi. Sunucu belirler, geri gönderilmez.
 */
export type MonthlyEntry = Record<EntryAmount, number> & Record<EntryBase, number | null>
  & { taxBasesFromStatement: boolean; paidDebts: { garnishmentId: number; amount: number }[] };
/** Tutarlar metin gider, ondalık hatası olmaz. */
export type WrittenEntry = Record<EntryAmount, string> & Record<EntryBase, string | null> & { paidDebts: { garnishmentId: number; amount: string }[] };

export type GarnishmentDebt = { garnishmentId: number; office: string; fileNumber: string };

/** @property payslips Kişinin o ay çalıştığı her dönem; ay kapalı değilse ya da kişi kapanışta yoksa boş. */
export type PayrollPersonDetail = {
  employeeId: number; firstName: string; lastName: string; state: PayrollState; payslips: Payslip[];
  entry: { version: string | null; values: MonthlyEntry };
  external: { version: string | null; amounts: { line: StatementLine; amount: number }[] };
  debts: GarnishmentDebt[];
};

export type RowMessage = { row: number; message: string };
export type TaxBaseDoubt =
  | "SeveralRows" | "MonthNotConfirmed" | "ExemptionNotApplied" | "NotEmployedEarlier" | "Rehired" | "LooksUnpaid" | "IncomeTaxMissing" | "IncomeTaxDiffers";
/**
 * Dökümden çıkan, bu aydan önce birikmiş matrah.
 * @property minimumWageTaxBase Dökümde yoktur, hesaplanır. Yazılmadıysa, istisna çalışılan ayların hepsinde uygulandıysa çıkan tutardır.
 * @property current Dokunulmadıysa bugünkü matrah.
 */
export type ImportedTaxBase = {
  employeeId: number; firstName: string; lastName: string; result: "Filled" | "NeedsEntry" | "Removed" | "DiffersFromEntered" | "DiffersFromPayroll";
  taxBase: number; minimumWageTaxBase: number | null; months: number; current: number | null; doubt: TaxBaseDoubt | null;
};
/** @property monthStated Dosyada ay yazıyor ve açık ayla aynı. @property problems Yazılmayan satırlar. @property warnings Yazılan ama bakılması gerekenler. */
export type ExternalImportReport = { saved: number; problems: RowMessage[]; warnings: RowMessage[]; taxBases: ImportedTaxBase[]; monthStated: boolean };

export type PersonMonth = { companyId: number; employeeId: number; month: Month };

const root = (companyId: number, month: Month) => `/firmalar/${companyId}/bordro/${month}-01`;
const personRoot = ({ companyId, employeeId, month }: PersonMonth) => `${root(companyId, month)}/personel/${employeeId}`;
const settingsRoot = (companyId: number) => `/firmalar/${companyId}/bordro-ayarlari`;
const allKey = (companyId: number) => [...payKey(companyId), "payroll"];

// Ay başka bir ekranda kapanıp açılır, icra başka bir ekranda yazılır; dönünce yeniden okunmalı.
export const usePayrollMonth = (companyId: number, month: Month) =>
  useQuery({
    queryKey: [...allKey(companyId), month],
    queryFn: ({ signal }) => apiFetch<PayrollMonth>(root(companyId, month), { signal }),
    staleTime: 0,
  });

export const usePayrollPerson = (person: PersonMonth) =>
  useQuery({
    queryKey: [...allKey(person.companyId), person.month, person.employeeId],
    queryFn: ({ signal }) => apiFetch<PayrollPersonDetail>(personRoot(person), { signal }),
    staleTime: 0,
  });

export const usePayrollSettings = (companyId: number) =>
  useQuery({
    queryKey: [...allKey(companyId), "settings"],
    queryFn: ({ signal }) => apiFetch<PayrollSettings[]>(settingsRoot(companyId), { signal }),
  });

export const saveEntry = (person: PersonMonth, version: string | null, values: WrittenEntry) =>
  apiFetch<void>(`${personRoot(person)}/girdiler`, { method: "PUT", body: { version, values } });

/** @param amounts Yalnız yazılan kalemler; boş liste dökümü siler. */
export const saveExternal = (person: PersonMonth, version: string | null, amounts: { line: StatementLine; amount: string }[]) =>
  apiFetch<void>(`${personRoot(person)}/dokum`, { method: "PUT", body: { version, amounts } });

export const downloadExternalTemplate = (companyId: number, month: Month) => apiDownload(`${root(companyId, month)}/dokum-sablonu`);

export const importExternal = (companyId: number, month: Month, file: File) => {
  const body = new FormData();
  body.append("file", file);
  return apiFetch<ExternalImportReport>(`${root(companyId, month)}/dokum`, { method: "POST", body });
};

/** @param requestId Onay başına bir kez üretilir. */
export const approvePayroll = (companyId: number, month: Month, requestId: string, fingerprint: string, acceptsOpenItems: boolean) =>
  apiFetch<void>(`${root(companyId, month)}/onayla`, { method: "POST", body: { requestId, fingerprint, acceptsOpenItems } });

export const withdrawPayroll = (companyId: number, month: Month, payrollId: number, reason: string) =>
  apiFetch<void>(`${root(companyId, month)}/onayi-geri-al`, { method: "POST", body: { payrollId, reason } });

export const savePayrollSettings = (
  companyId: number, effectiveFrom: string, version: string | null, mealPayment: MealPayment | null, employerDiscount: EmployerDiscount | null,
) => apiFetch<void>(`${settingsRoot(companyId)}/${effectiveFrom}`, { method: "PUT", body: { version, mealPayment, employerDiscount } });

export const deletePayrollSettings = (companyId: number, { effectiveFrom, version }: PayTerm) =>
  apiFetch<void>(`${settingsRoot(companyId)}/${effectiveFrom}/sil`, { method: "POST", body: { version } });
