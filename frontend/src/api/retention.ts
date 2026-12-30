import { keepPreviousData, useQuery, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { Role } from "./companies";

/** Saklama süresini ve süresi dolanları yalnız firma yetkilisi görür; sunucudaki kuralın eşi. */
export const canManageRetention = (role: Role) => role === "CompanyAdmin";

type Page<T> = { items: T[]; total: number; page: number; pageSize: number };

/**
 * Yasal alt sınır.
 * @property start `NextCalendarYear` ise süre, ayrılışı izleyen yılın başından sayılır.
 */
export type RetentionMinimum = {
  years: number; start: "LeavingDay" | "NextCalendarYear"; checkedOn: string; types: string[];
  sources: { title: string; publishedOn: string; url: string }[];
};
/** @property currentId Süreyi değiştirirken geri gönderilir; hiç seçilmediyse boştur. @property history Yeniden eskiye. */
export type RetentionSetting = {
  years: number; currentId: number | null; history: { years: number; setAtUtc: string; setByName: string }[]; minimums: RetentionMinimum[];
};

export type ExpiredState = "OnFile" | "Withdrawn" | "SubmissionPending" | "SubmissionRejected" | "SubmissionTakenBack";

/** @property version Arşivdeki belgede doludur; boşsa kayıt çalışanın gönderdiği belgedir. @property keptUntil Saklanması gereken son gün. */
export type ExpiredDocument = {
  id: number; state: ExpiredState; version: string | null; type: string; fileName: string | null; addedAtUtc: string; keptUntil: string; unreadable: boolean;
};
export type ExpiredPerson = { employeeId: number; firstName: string; lastName: string; leftOn: string; documents: ExpiredDocument[] };

/** @property fileRemovedAtUtc Boşsa belge silinmiştir ama dosyası diskten henüz kaldırılamamıştır. */
export type Erasure = {
  id: number; employeeId: number; firstName: string; lastName: string; type: string; isSubmission: boolean;
  approvedAtUtc: string; approvedByName: string; approvedByEmail: string; fileRemovedAtUtc: string | null;
};

const root = (companyId: number) => `/firmalar/${companyId}/saklama-suresi`;

const useRetention = <T,>(companyId: number, path: string) =>
  useQuery({
    queryKey: ["retention", companyId, path],
    queryFn: ({ signal }) => apiFetch<T>(`${root(companyId)}${path}`, { signal }),
    placeholderData: keepPreviousData,
    // Silinecek liste eski olmamalı.
    staleTime: 0,
  });

export const useRetentionSetting = (companyId: number) => useRetention<RetentionSetting>(companyId, "");
export const useExpiredDocuments = (companyId: number, page: number) => useRetention<Page<ExpiredPerson>>(companyId, `/dolanlar?page=${page}`);
export const useErasures = (companyId: number, page: number) => useRetention<Page<Erasure>>(companyId, `/silinenler?page=${page}`);
/** Dosyası diskten henüz kaldırılamayanlar; ekran yalnız sayısını söyler. */
export const useUnfinishedErasures = (companyId: number) => useRetention<Page<Erasure>>(companyId, "/silinenler?unfinished=true&pageSize=1");

export const saveRetention = (companyId: number, years: number, seenId: number | null) =>
  apiFetch<void>(root(companyId), { method: "PUT", body: { years, seenId } });

/** @property filesRemaining Firmanın silinmiş belgelerinden dosyası diskten henüz kaldırılamayanlar. */
export type ErasureResult = { filesRemaining: number };

/** Geri alınamaz; ya hepsi silinir ya hiçbiri. Yanıtı gelmeyen istek aynen yinelenebilir. */
export const eraseDocuments = (companyId: number, employeeId: number, documents: ExpiredDocument[]) =>
  apiFetch<ErasureResult>(`/firmalar/${companyId}/personel/${employeeId}/saklama-suresi/sil`, {
    method: "POST",
    body: {
      documents: documents.flatMap(({ id, version }) => (version === null ? [] : { id, version })),
      submissions: documents.flatMap(({ id, version, state }) => (version === null ? { id, state } : [])),
      confirmedPermanent: true,
    },
  });

/** Kaldırılamayan dosyaları yeniden dener. */
export const finishErasures = (companyId: number) => apiFetch<void>(`${root(companyId)}/tamamla`, { method: "POST" });

/** Süre değişince liste; belge silinince kişinin arşivi, gelen belgeler ve icranın yazıya bağlantısı da değişir. */
export const reloadRetention = (client: QueryClient, companyId: number) =>
  Promise.all(["retention", "documents", "submissions", "garnishments"].map((list) => client.invalidateQueries({ queryKey: [list, companyId] })));
