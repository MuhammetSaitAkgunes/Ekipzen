import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { apiDownload, apiFetch } from "./client";
import type { Role } from "./companies";
import type { Month } from "./timesheets";

export type PayrollFileFormat = { code: string; name: string };

/**
 * Personel dosyasına girebilecek bir kişinin bir çalışma dönemi; aynı ay çıkıp yeniden giren iki satırdır.
 * @property startsInMonth Bu ay işe girdi.
 * @property missing Biçimin zorunlu tuttuğu boş alanlar; doluysa kişi dosyaya alınamaz.
 * @property notes Dosya yüklendikten sonra programda elle bakılacaklar.
 */
export type FilePerson = {
  employeeId: number; firstName: string; lastName: string; hireDate: string; terminationDate: string | null; startsInMonth: boolean;
  missing: string[]; notes: string[];
};
export type EmploymentKey = Pick<FilePerson, "employeeId" | "hireDate">;

export type FileDownload = {
  id: number; downloadedAtUtc: string; role: Role; name: string; email: string; kind: "Employees" | "Timesheet"; format: string; month: string;
  rowCount: number;
};
export type FileDownloadPage = { items: FileDownload[]; total: number; page: number; pageSize: number };

const root = (companyId: number) => `/firmalar/${companyId}/dosyalar`;
const period = (month: Month) => ({ year: Number(month.slice(0, 4)), month: Number(month.slice(5)) });

/** Sunucudaki kuralın eşi: indirme kaydını yalnız firma yetkilisi okur. */
export const canReadDownloads = (role: Role) => role === "CompanyAdmin";

export const downloadsKey = (companyId: number) => ["payroll-file-downloads", companyId];

export const usePayrollFileFormats = (companyId: number) =>
  useQuery({
    queryKey: ["payroll-file-formats", companyId],
    queryFn: ({ signal }) => apiFetch<PayrollFileFormat[]>(`${root(companyId)}/bicimler`, { signal }),
  });

export const useFilePeople = (companyId: number, format: string, month: Month) =>
  useQuery({
    queryKey: ["payroll-file-people", companyId, format, month],
    queryFn: ({ signal }) => {
      const asked = period(month);
      return apiFetch<FilePerson[]>(`${root(companyId)}/personel?format=${format}&year=${asked.year}&month=${asked.month}`, { signal });
    },
    // Kişi eksiği kartta tamamlayıp geri döner; eski eksik görünmemeli.
    staleTime: 0,
  });

export const downloadEmployeeFile = (companyId: number, format: string, month: Month, people: EmploymentKey[]) =>
  apiDownload(`${root(companyId)}/personel`, {
    method: "POST", body: { format, ...period(month), people: people.map(({ employeeId, hireDate }) => ({ employeeId, hireDate })) },
  });

export const useFileDownloads = (companyId: number, page: number) =>
  useQuery({
    queryKey: [...downloadsKey(companyId), page],
    queryFn: ({ signal }) => apiFetch<FileDownloadPage>(`${root(companyId)}/indirmeler?page=${page}`, { signal }),
    placeholderData: keepPreviousData,
    staleTime: 0,
  });
