import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";

export type RequiredType = { code: string; name: string };
export type ExpiredDocument = { type: string; expiresOn: string };

/** Zorunlu belgesi eksik ya da süresi dolmuş personel. @property missing Tür kodları. */
export type EmployeeGaps = {
  id: number;
  firstName: string;
  lastName: string;
  terminationDate: string | null;
  missing: string[];
  expired: ExpiredDocument[];
};

/** @property available `false` ise firma şu an okunamadı, `employees` boş gelir. */
export type CompanyGaps = { id: number; name: string; available: boolean; employees: EmployeeGaps[] };
export type AllGaps = { types: RequiredType[]; companies: CompanyGaps[] };

/** Belge başka bir ekranda ya da sekmede yüklenir; listeye her dönüşte yeniden okunur. */
const alwaysFresh = { staleTime: 0 };

export const useAllGaps = () =>
  useQuery({
    queryKey: ["document-gaps"],
    queryFn: ({ signal }) => apiFetch<AllGaps>("/eksik-belgeler", { signal }),
    ...alwaysFresh,
  });

export const useCompanyGaps = (companyId: number) =>
  useQuery({
    queryKey: ["document-gaps", companyId],
    queryFn: ({ signal }) =>
      apiFetch<{ types: RequiredType[]; employees: EmployeeGaps[] }>(`/firmalar/${companyId}/eksik-belgeler`, { signal }),
    ...alwaysFresh,
  });
