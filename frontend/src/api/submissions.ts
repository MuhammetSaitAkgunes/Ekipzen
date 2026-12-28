import { useQuery, type QueryClient } from "@tanstack/react-query";
import { apiDownload, apiFetch } from "./client";
import { refreshDocuments, type DocumentDetails } from "./documents";

export type SubmissionStatus = "Pending" | "Accepted" | "Rejected" | "TakenBack";

/** Çalışanın gönderdiği belge. Kabul edilene kadar özlük arşivinde değildir. */
export type Submission = {
  id: number; document: DocumentDetails; fileName: string; sizeBytes: number; sentAtUtc: string; status: SubmissionStatus;
  messageToEmployee: string | null; unreadable: boolean;
};
export type PendingSubmission = { employeeId: number; firstName: string; lastName: string; submission: Submission };

const listKey = (companyId: number) => ["submissions", companyId];
const path = (companyId: number, { employeeId, submission }: PendingSubmission) =>
  `/firmalar/${companyId}/personel/${employeeId}/gelen-belgeler/${submission.id}`;

/** Firmada karar bekleyen belgeler, en eskisi önce. */
export const usePendingSubmissions = (companyId: number) =>
  useQuery({
    queryKey: listKey(companyId),
    queryFn: ({ signal }) => apiFetch<PendingSubmission[]>(`/firmalar/${companyId}/gelen-belgeler`, { signal }),
  });

export const downloadSubmission = (companyId: number, item: PendingSubmission) => apiDownload(`${path(companyId, item)}/dosya`);

/** @param document Arşive yazılacak bilgi; tür ve son tarih düzeltilmiş olabilir. */
export const acceptSubmission = (companyId: number, item: PendingSubmission, document: DocumentDetails) =>
  apiFetch<Submission>(`${path(companyId, item)}/kabul`, { method: "POST", body: { document } });

/** @param message Çalışanın okuyacağı neden. */
export const rejectSubmission = (companyId: number, item: PendingSubmission, message: string) =>
  apiFetch<Submission>(`${path(companyId, item)}/ret`, { method: "POST", body: { message } });

/** Kabul edilen belge arşive, eksik ve süre listelerine de yansır. */
export const reloadSubmissions = (client: QueryClient, companyId: number, employeeId: number) => Promise.all([
  client.invalidateQueries({ queryKey: listKey(companyId) }),
  refreshDocuments(client, { companyId, employeeId }),
  client.invalidateQueries({ queryKey: ["document-gaps"] }),
  client.invalidateQueries({ queryKey: ["expiring-documents"] }),
]);
