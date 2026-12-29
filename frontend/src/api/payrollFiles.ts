import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { apiDownload, apiFetch } from "./client";
import type { Role } from "./companies";
import type { Month } from "./timesheets";

export type PayrollFileFormat = { code: string; name: string };

/**
 * Dosyaya girebilecek bir kişinin bir çalışma dönemi; aynı ay çıkıp yeniden giren iki satırdır.
 * @property preselected Kişi değiştirmezse dosyaya girer: personel dosyasında o ay işe girenler, puantajda herkes.
 * @property missing Biçimin zorunlu tuttuğu boş alanlar; doluysa kişi dosyaya alınamaz.
 * @property notes Dosya yüklendikten sonra programda elle bakılacaklar.
 */
export type FilePerson = {
  employeeId: number; firstName: string; lastName: string; hireDate: string; terminationDate: string | null; preselected: boolean;
  missing: string[]; notes: string[];
};
type EmploymentKey = Pick<FilePerson, "employeeId" | "hireDate">;

/**
 * @property closingId Listenin okunduğu kapanış, indirirken geri gider. Ay kapalı değilse boştur.
 * @property addedLater Kapanıştan sonra eklendiği için dosyada olmayan kişi sayısı.
 */
export type TimesheetFilePreview = { closingId: number | null; closedAtUtc: string | null; addedLater: number; people: FilePerson[] };

export type FileDownload = {
  id: number; downloadedAtUtc: string; role: Role; name: string; email: string; kind: "Employees" | "Timesheet"; format: string; month: string;
  rowCount: number;
};
export type FileDownloadPage = { items: FileDownload[]; total: number; page: number; pageSize: number };

const root = (companyId: number) => `/firmalar/${companyId}/dosyalar`;
const period = (month: Month) => ({ year: Number(month.slice(0, 4)), month: Number(month.slice(5)) });
const preview = <T>(companyId: number, file: "personel" | "puantaj", format: string, month: Month, signal: AbortSignal) => {
  const asked = period(month);
  return apiFetch<T>(`${root(companyId)}/${file}?format=${format}&year=${asked.year}&month=${asked.month}`, { signal });
};
const keysOf = (people: FilePerson[]): EmploymentKey[] => people.map(({ employeeId, hireDate }) => ({ employeeId, hireDate }));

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
    queryFn: ({ signal }) => preview<FilePerson[]>(companyId, "personel", format, month, signal),
    // Kişi eksiği kartta tamamlayıp geri döner; eski eksik görünmemeli.
    staleTime: 0,
  });

/** Ay başka bir sekmede ya da başkası tarafından açılıp kapatılabilir; her girişte yeniden okunur. */
export const useTimesheetFile = (companyId: number, format: string, month: Month) =>
  useQuery({
    queryKey: ["timesheet-file", companyId, format, month],
    queryFn: ({ signal }) => preview<TimesheetFilePreview>(companyId, "puantaj", format, month, signal),
    staleTime: 0,
  });

export const downloadEmployeeFile = (companyId: number, format: string, month: Month, people: FilePerson[]) =>
  apiDownload(`${root(companyId)}/personel`, { method: "POST", body: { format, ...period(month), people: keysOf(people) } });

export const downloadTimesheetFile = (companyId: number, format: string, month: Month, closingId: number, people: FilePerson[]) =>
  apiDownload(`${root(companyId)}/puantaj`, { method: "POST", body: { format, ...period(month), closingId, people: keysOf(people) } });

export const useFileDownloads = (companyId: number, page: number) =>
  useQuery({
    queryKey: [...downloadsKey(companyId), page],
    queryFn: ({ signal }) => apiFetch<FileDownloadPage>(`${root(companyId)}/indirmeler?page=${page}`, { signal }),
    placeholderData: keepPreviousData,
    staleTime: 0,
  });
