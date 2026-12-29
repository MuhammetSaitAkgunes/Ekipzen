import { useQuery, type QueryClient } from "@tanstack/react-query";
import { apiDownload, apiFetch } from "./client";
import { documentForm, type DocumentChoice, type DocumentUpload } from "./documents";
import type { LeaveDetails, LeaveStatus, LeaveType } from "./leaves";
import type { Earning } from "./payroll";
import type { SubmissionStatus } from "./submissions";

/** Çalışanın kendi kaydı. Adreslerde personel numarası yoktur; kimin kaydı olduğunu sunucu erişimden bilir. */
export type MyProfile = { companyName: string; firstName: string; lastName: string; jobTitle: string | null; hireDate: string };

/**
 * @property days Onaylandıysa düşülen, bekliyorsa düşülecek gün; sayılamıyorsa `null`.
 * @property message Karar verenin çalışana yazdığı açıklama.
 */
export type MyLeave = {
  id: number; version: string; type: string | null; startDate: string; endDate: string; status: LeaveStatus; days: number | null;
  note: string | null; message: string | null; canTakeBack: boolean;
};
/** @property lacksOpening Önceki yılların kullanımı girilmemiş; bakiye yüksek görünebilir. */
export type MyLeaves = { available: number; pendingDays: number; lacksOpening: boolean; requests: MyLeave[] };

/** @property canSend Çalışan bu türü gönderebilir; değilse yalnız firmanın eklediğini görür. */
export type MyDocumentType = DocumentChoice & { canSend: boolean };
export type MySubmission = {
  id: number; type: string | null; expiresOn: string | null; fileName: string; sentAtUtc: string; status: SubmissionStatus; message: string | null;
};
export type MyFiledDocument = { id: number; type: string; expiresOn: string | null; filedAtUtc: string };
export type MyDocuments = { submissions: MySubmission[]; onFile: MyFiledDocument[] };

export type MyPayslipMonth = { month: string; approvedAtUtc: string };
/** @property garnishmentTotal İcra ve nafaka toplamı. @property amountPayable Ele geçen. */
export type MyPayslip = MyPayslipMonth & { premiumDays: number; earnings: Earning[]; appliesMinimumWageExemption: boolean } & Record<
  | "grossPay" | "premiumBase" | "employeePremium" | "employeeUnemployment" | "taxBase" | "cumulativeTaxBase" | "incomeTaxExemption"
  | "incomeTax" | "stampTax" | "netPay" | "garnishmentTotal" | "otherDeductions" | "amountPayable", number>;

const root = (companyId: number) => `/firmalar/${companyId}/ben`;
const leavesKey = (companyId: number) => ["me", companyId, "leaves"];
const documentsKey = (companyId: number) => ["me", companyId, "documents"];

export const useMyProfile = (companyId: number) =>
  useQuery({
    queryKey: ["me", companyId, "profile"],
    queryFn: ({ signal }) => apiFetch<MyProfile>(root(companyId), { signal }),
  });

export const useMyLeaves = (companyId: number) =>
  useQuery({
    queryKey: leavesKey(companyId),
    queryFn: ({ signal }) => apiFetch<MyLeaves>(`${root(companyId)}/izinler`, { signal }),
  });

export const useMyLeaveTypes = (companyId: number) =>
  useQuery({
    queryKey: ["me", companyId, "leave-types"],
    queryFn: ({ signal }) => apiFetch<LeaveType[]>(`${root(companyId)}/izin-turleri`, { signal }),
    staleTime: Infinity,
  });

/** @param requestId Form başına bir kez üretilir; yinelenen gönderim ikinci bir talep açmaz. */
export const requestLeave = (companyId: number, requestId: string, leave: Record<keyof LeaveDetails, string | null>) =>
  apiFetch<MyLeave>(`${root(companyId)}/izinler`, { method: "POST", body: { requestId, leave } });

export const takeBackLeave = (companyId: number, { id, version }: MyLeave) =>
  apiFetch<MyLeave>(`${root(companyId)}/izinler/${id}/geri-al`, { method: "POST", body: { version } });

export const reloadMyLeaves = (client: QueryClient, companyId: number) => client.invalidateQueries({ queryKey: leavesKey(companyId) });

export const useMyDocumentTypes = (companyId: number) =>
  useQuery({
    queryKey: ["me", companyId, "document-types"],
    queryFn: ({ signal }) => apiFetch<MyDocumentType[]>(`${root(companyId)}/belge-turleri`, { signal }),
    staleTime: Infinity,
  });

export const useMyDocuments = (companyId: number) =>
  useQuery({
    queryKey: documentsKey(companyId),
    queryFn: ({ signal }) => apiFetch<MyDocuments>(`${root(companyId)}/belgeler`, { signal }),
  });

export const sendMyDocument = (companyId: number, upload: DocumentUpload) =>
  apiFetch<MySubmission>(`${root(companyId)}/belgeler`, { method: "POST", body: documentForm(upload) });

export const takeBackDocument = (companyId: number, id: number) =>
  apiFetch<void>(`${root(companyId)}/belgeler/${id}/geri-al`, { method: "POST" });

export const downloadMySubmission = (companyId: number, id: number) => apiDownload(`${root(companyId)}/belgeler/${id}/dosya`);

export const downloadMyFiledDocument = (companyId: number, id: number) => apiDownload(`${root(companyId)}/dosyam/${id}/dosya`);

export const reloadMyDocuments = (client: QueryClient, companyId: number) => client.invalidateQueries({ queryKey: documentsKey(companyId) });

// Müşavir onayını geri alınca bordro kapanır; eski yanıt ekranda kalmamalı.
export const useMyPayslips = (companyId: number) =>
  useQuery({
    queryKey: ["me", companyId, "payslips"],
    queryFn: ({ signal }) => apiFetch<MyPayslipMonth[]>(`${root(companyId)}/bordrolar`, { signal }),
    staleTime: 0,
  });

export const useMyPayslip = (companyId: number, month: string) =>
  useQuery({
    queryKey: ["me", companyId, "payslips", month],
    queryFn: ({ signal }) => apiFetch<MyPayslip>(`${root(companyId)}/bordrolar/${month}`, { signal }),
    staleTime: 0,
  });
