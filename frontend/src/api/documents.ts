import { useQuery, type QueryClient } from "@tanstack/react-query";
import { apiDownload, apiFetch } from "./client";

/** @property hasExpiry Bu türün süresi dolabilir; form son tarihi sorar. */
export type DocumentType = { code: string; name: string; requirement: "Optional" | "Always" | "AfterTermination"; hasExpiry: boolean };
/** Seçim kutusunun bildiği kadarı. */
export type DocumentChoice = Pick<DocumentType, "code" | "name" | "hasExpiry">;
export type DocumentCategory = { code: string; name: string; types: DocumentType[] };

/** Belgenin sonradan düzeltilebilen bilgisi. Tarih `2027-12-31` biçimindedir. */
export type DocumentDetails = { type: string; expiresOn: string | null; description: string | null };

/** @property version Düzeltirken geri gönderilir. @property withdrawal Doluysa belge geri çekilmiştir, açılamaz. */
export type EmployeeDocument = {
  id: number;
  version: string;
  document: DocumentDetails;
  fileName: string;
  sizeBytes: number;
  uploadedAtUtc: string;
  withdrawal: { atUtc: string; reason: string } | null;
  /** Kaydın şifresi çözülemedi: türü ve son tarihi doğru, adı ve metinleri boştur. */
  unreadable?: boolean;
};

export type DocumentUpload = { requestId: string; details: DocumentDetails; file: File };

/** Bir personelin özlük dosyası. */
export type Folder = { companyId: number; employeeId: number };

/** Sunucudaki sınırla aynıdır; büyük dosya boşuna gönderilmesin. */
export const MAX_FILE_BYTES = 10 * 1024 * 1024;
export const ACCEPTED_FILES = ".pdf,.jpg,.jpeg,.png,.docx";

const root = ({ companyId, employeeId }: Folder) => `/firmalar/${companyId}/personel/${employeeId}/belgeler`;
const listKey = ({ companyId, employeeId }: Folder) => ["documents", companyId, employeeId];

export const useDocumentCategories = (companyId: number) =>
  useQuery({
    queryKey: ["document-categories", companyId],
    queryFn: ({ signal }) => apiFetch<DocumentCategory[]>(`/firmalar/${companyId}/belge-turleri`, { signal }),
    staleTime: Infinity,
  });

export const useDocuments = (folder: Folder) =>
  useQuery({
    queryKey: listKey(folder),
    queryFn: ({ signal }) => apiFetch<EmployeeDocument[]>(root(folder), { signal }),
  });

export const refreshDocuments = (client: QueryClient, folder: Folder) =>
  client.invalidateQueries({ queryKey: listKey(folder) });

/** `requestId` form başına bir kez üretilir; yinelenen yükleme ikinci bir belge açmaz. */
export const documentForm = ({ requestId, details, file }: DocumentUpload) => {
  const body = new FormData();
  body.set("requestId", requestId);
  body.set("type", details.type);
  body.set("expiresOn", details.expiresOn ?? "");
  body.set("description", details.description ?? "");
  body.set("file", file);
  return body;
};

export const uploadDocument = (folder: Folder, upload: DocumentUpload) =>
  apiFetch<EmployeeDocument>(root(folder), { method: "POST", body: documentForm(upload) });

export const updateDocument = (folder: Folder, { id, version }: EmployeeDocument, document: DocumentDetails) =>
  apiFetch<EmployeeDocument>(`${root(folder)}/${id}`, { method: "PUT", body: { version, document } });

export const withdrawDocument = (folder: Folder, id: number, reason: string) =>
  apiFetch<EmployeeDocument>(`${root(folder)}/${id}/geri-cek`, { method: "POST", body: { reason } });

export const downloadDocument = (folder: Folder, id: number) => apiDownload(`${root(folder)}/${id}/dosya`);
