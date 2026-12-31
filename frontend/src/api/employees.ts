import { keepPreviousData, useQuery, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { reloadLeaves } from "./leaves";
import { reloadPay } from "./pay";

/** Karttaki alanlar; tarihler `2026-01-05` biçimindedir. Boş alan `null` gelir. */
export type EmployeeCard = {
  firstName: string | null;
  lastName: string | null;
  nationalId: string | null;
  birthDate: string | null;
  gender: string | null;
  educationLevel: string | null;
  phone: string | null;
  email: string | null;
  address: string | null;
  emergencyContactName: string | null;
  emergencyContactPhone: string | null;
  hireDate: string | null;
  terminationDate: string | null;
  /** SGK'nın iki haneli kodu. */
  terminationReason: string | null;
  jobTitle: string | null;
  department: string | null;
  occupationCode: string | null;
  contractType: string | null;
  workType: string | null;
  iban: string | null;
  bankName: string | null;
  /** Adı ya da kodu. */
  bankBranch: string | null;
  bankAccountNumber: string | null;
  /** SGK sicil no; çoğu kişide TC kimlik nosudur. */
  insuranceNumber: string | null;
};

/** Biten bir çalışma dönemi ve o dönemin iş bilgileri. */
export type PastEmployment = Pick<EmployeeCard, "terminationReason" | "jobTitle" | "department" | "occupationCode" | "contractType" | "workType"> & {
  id: number;
  hireDate: string;
  terminationDate: string;
};

/**
 * @property version Düzeltirken geri gönderilir; kart arada değiştiyse sunucu reddeder.
 * @property pastEmployments Önceki dönemler, en yenisi önce; kartın kendisi en son dönemi anlatır.
 */
export type Employee = { id: number; version: string; employee: EmployeeCard; pastEmployments: PastEmployment[] };

/** Resmî bir listedeki kod, `03`, ve listedeki açıklaması. */
export type NamedCode = { code: string; name: string };
/** @property incentives Sigorta primi teşviklerinin kanun numaraları. */
export type EmployeeCodes = { terminationReasons: NamedCode[]; incentives: NamedCode[] };

/** @property terminationDate Boşsa personel çalışıyordur. */
export type EmployeeListItem = {
  id: number;
  firstName: string;
  lastName: string;
  jobTitle: string | null;
  department: string | null;
  hireDate: string;
  terminationDate: string | null;
  hasNationalId: boolean;
};

export type EmployeeStatus = "Active" | "Left";
export type EmployeeSearch = { search: string; status: EmployeeStatus | null; page: number };
export type EmployeePage = { items: EmployeeListItem[]; total: number; page: number; pageSize: number };

const root = (companyId: number) => `/firmalar/${companyId}/personel`;
const listKey = (companyId: number) => ["employees", companyId];
const cardKey = (companyId: number, id: number) => ["employee", companyId, id];

/** Aranan ad ya da TC adrese yazılmaz, gövdeyle gider: adresler sunucu günlüklerinde kalır. */
export const useEmployees = (companyId: number, search: EmployeeSearch) =>
  useQuery({
    queryKey: [...listKey(companyId), search],
    queryFn: ({ signal }) => apiFetch<EmployeePage>(`${root(companyId)}/ara`, { method: "POST", body: search, signal }),
    placeholderData: keepPreviousData,
  });

export const useEmployee = (companyId: number, id: number) =>
  useQuery({
    queryKey: cardKey(companyId, id),
    queryFn: ({ signal }) => apiFetch<Employee>(`${root(companyId)}/${id}`, { signal }),
  });

/** Sürüm değişmeden değişmez; sayfa açık kaldıkça bir kez okunur. */
export const useEmployeeCodes = (companyId: number) =>
  useQuery({
    queryKey: ["employee-codes", companyId],
    queryFn: ({ signal }) => apiFetch<EmployeeCodes>(`${root(companyId)}/kodlar`, { signal }),
    staleTime: Infinity,
  });

/** @property items En çok 50 meslek. @property total Aramaya uyanların hepsi. */
export type OccupationMatches = { items: NamedCode[]; total: number };

const occupationSearch = (companyId: number, search: string) => ({
  queryKey: ["occupations", companyId, search],
  queryFn: ({ signal }: { signal: AbortSignal }) =>
    apiFetch<OccupationMatches>(`${root(companyId)}/meslekler?${new URLSearchParams({ ara: search })}`, { signal }),
  staleTime: Infinity,
});

/** SGK meslek kodlarında arama. Liste binlerce satırdır; sunucuda aranır, tarayıcıya yalnız bulunanlar gelir. */
export const useOccupations = (companyId: number, search: string) =>
  useQuery({ ...occupationSearch(companyId, search), placeholderData: keepPreviousData });

/** Kodun meslek adı; kod listede yoksa ya da liste okunamadıysa boş kalır. */
export const useOccupationName = (companyId: number, code: string) =>
  useQuery({
    ...occupationSearch(companyId, code),
    enabled: code !== "",
    select: ({ items }) => items.find((item) => item.code === code)?.name,
  }).data;

/** @param requestId Form başına bir kez üretilir; yinelenen gönderim ikinci bir kart açmaz. */
export const createEmployee = (companyId: number, requestId: string, employee: EmployeeCard) =>
  apiFetch<Employee>(root(companyId), { method: "POST", body: { requestId, employee } });

/** @param datesWereWrong Biten dönemi silen düzeltmede kişinin ayrıca verdiği onay. */
export const updateEmployee = (companyId: number, { id, version }: Employee, employee: EmployeeCard, datesWereWrong: boolean) =>
  apiFetch<Employee>(`${root(companyId)}/${id}`, { method: "PUT", body: { version, employee, datesWereWrong } });

/** Biten dönem kartta saklanır, `employee` yeni dönemi anlatır. @param requestId Form başına bir kez üretilir. */
export const rehireEmployee = (companyId: number, { id, version }: Employee, requestId: string, employee: EmployeeCard) =>
  apiFetch<Employee>(`${root(companyId)}/${id}/yeniden-ise-al`, { method: "POST", body: { requestId, version, employee } });

/** Biten dönemin yalnız ayrılış nedeni. @param reason Boşsa neden silinir. */
export const correctPastReason = (companyId: number, { id, version }: Employee, pastEmploymentId: number, reason: string | null) =>
  apiFetch<Employee>(`${root(companyId)}/${id}/onceki-donemler/${pastEmploymentId}/ayrilis-nedeni`, {
    method: "PUT", body: { version, terminationReason: reason },
  });

/** Kaydedilen kart hemen görünür; listeler, izin hesabı ve ücret kayıtları yeniden okunur: ikisi de çalışma dönemlerine bağlıdır. */
export const rememberEmployee = (client: QueryClient, companyId: number, saved: Employee) => {
  client.setQueryData(cardKey(companyId, saved.id), saved);
  void client.invalidateQueries({ queryKey: listKey(companyId) });
  void reloadLeaves(client, companyId);
  void reloadPay(client, companyId);
};

/** Eldeki kart eskimiş; sıradaki açılışta sunucudan okunur. */
export const forgetEmployee = (client: QueryClient, companyId: number, id: number) =>
  client.removeQueries({ queryKey: cardKey(companyId, id) });

/** Açık duran kart başka biri düzeltince eskir; yerinde yeniden okunur. */
export const reloadEmployee = (client: QueryClient, companyId: number, id: number) =>
  client.invalidateQueries({ queryKey: cardKey(companyId, id) });
