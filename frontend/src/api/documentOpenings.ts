import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { Role } from "./companies";

/**
 * Bir belgenin bir kez açılması ya da indirilmesi.
 * @property role Açanın o andaki rolü; `Employee` ise belge kişinin kendisinindir ve `name` boştur.
 * @property employeeId Belgenin sahibi, açan değil.
 * @property isSubmission Arşivdeki belge değil, çalışanın gönderdiği hali açıldı.
 */
export type DocumentOpening = {
  id: number; openedAtUtc: string; role: Role; name: string | null; email: string; employeeId: number; firstName: string; lastName: string;
  type: string; addedAtUtc: string; isSubmission: boolean;
};
export type DocumentOpeningPage = { items: DocumentOpening[]; total: number; page: number; pageSize: number };

/** Sunucudaki kuralın eşi: kaydı yalnız firma yetkilisi okur, ötekiler bağlantısını da görmez. */
export const canReadOpenings = (role: Role) => role === "CompanyAdmin";

/** @param employeeId Boşsa bütün personelin belgeleri. */
export const useDocumentOpenings = (companyId: number, employeeId: number | null, page: number) =>
  useQuery({
    queryKey: ["document-openings", companyId, employeeId, page],
    queryFn: ({ signal }) =>
      apiFetch<DocumentOpeningPage>(`/firmalar/${companyId}/belge-erisimleri?page=${page}${employeeId === null ? "" : `&employeeId=${employeeId}`}`, { signal }),
    placeholderData: keepPreviousData,
    // Kişi az önce açtığı belgeyi de kayıtta görmeli.
    staleTime: 0,
  });
