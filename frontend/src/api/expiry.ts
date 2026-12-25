import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";

/** @property daysLeft Son tarihe kalan gün; eksiyse süresi geçmiştir. */
export type ExpiringDocument = {
  companyId: number;
  companyName: string;
  documentId: number;
  employeeId: number;
  employeeName: string;
  typeName: string;
  expiresOn: string;
  daysLeft: number;
};

/** @property warningDays Belge son tarihine kaç gün kala listeye girer. */
export type ExpiringDocuments = {
  warningDays: number;
  companies: { id: number; name: string; available: boolean }[];
  documents: ExpiringDocument[];
};

/** Kişinin girebildiği bütün firmalar; hangi firmalara bakılacağını sunucu bilir. */
export const useExpiringDocuments = () =>
  useQuery({
    queryKey: ["expiring-documents"],
    queryFn: ({ signal }) => apiFetch<ExpiringDocuments>("/firmalar/belge-sureleri", { signal }),
    // Kişi buradan dosyaya gidip belgeyi yeniler ve döner; az önceki listeyi görmemeli.
    staleTime: 0,
  });
