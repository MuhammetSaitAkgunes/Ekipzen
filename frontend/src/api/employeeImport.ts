import { apiFetch } from "./client";
import type { EmployeeCard } from "./employees";
import type { PayrollStatusValues } from "./pay";

/** Dosyadaki bir sütunun karşılığı: karttaki bir alan, sigorta ve vergi durumu ya da ad ile soyadın birlikte durduğu sütun. */
export type ImportField = Capitalize<keyof EmployeeCard | keyof PayrollStatusValues> | "FullName";

/** @property example Sütundaki ilk değer; uzun numaraların yalnız sonu gelir. */
export type ImportColumn = { index: number; header: string | null; example: string | null; field: ImportField | null };

/** @property headerRow Başlıkların Excel'de görünen satırı. */
export type ImportColumns = { sheets: string[]; sheet: string; headerRow: number; columns: ImportColumn[] };

/** Sütun numarasına göre karşılığı; yazılmayan sütun aktarılmaz. */
export type Mapping = Record<number, ImportField>;
export type ImportSelection = { file: Blob; sheet: string; headerRow: number; mapping: Mapping };

export type ImportRow = {
  row: number;
  /** Excel'de gizli ya da süzülmüş; dosyayı açan kişi bu satırı görmez. */
  isHidden: boolean;
  status: "New" | "Added" | "Existing" | "Invalid";
  firstName: string | null;
  lastName: string | null;
  birthDate: string | null;
  hireDate: string | null;
  jobTitle: string | null;
  hasNationalId: boolean;
  employeeId: number | null;
  /** Zaten kayıtlıysa nereden anlaşıldığı. */
  note: string | null;
  issues: { field: ImportField; message: string }[];
};

/** Sunucudaki sınırla aynı; büyük dosya boşuna gönderilmez. */
export const MAX_FILE_MB = 5;

const toForm = (file: Blob, fields: Record<string, string | number | undefined>) => {
  const form = new FormData();
  // Dosyanın kendi adı gönderilmez; sunucunun ona ihtiyacı yoktur.
  form.set("file", file, "personel");
  for (const [name, value] of Object.entries(fields)) if (value !== undefined) form.set(name, String(value));
  return form;
};

const selectionForm = ({ file, sheet, headerRow, mapping }: ImportSelection, requestId?: string) =>
  toForm(file, {
    sheet, headerRow, requestId,
    ...Object.fromEntries(Object.entries(mapping).map(([column, field]) => [`columns[${column}]`, field])),
  });

const post = <T>(companyId: number, path: string, body: FormData) =>
  apiFetch<T>(`/firmalar/${companyId}/personel/aktarim${path}`, { method: "POST", body });

/** @param choice Yazılmazsa sayfayı ve başlık satırını sunucu bulur. */
export const readColumns = (companyId: number, file: Blob, choice: { sheet?: string; headerRow?: number } = {}) =>
  post<ImportColumns>(companyId, "/sutunlar", toForm(file, choice));

/** Hiçbir şey yazmaz. */
export const previewImport = async (companyId: number, selection: ImportSelection) =>
  (await post<{ rows: ImportRow[] }>(companyId, "/onizleme", selectionForm(selection))).rows;

/** @param requestId Önizlemeyle birlikte üretilir; yinelenen gönderim kimseyi iki kez eklemez. */
export const importEmployees = async (companyId: number, selection: ImportSelection, requestId: string) =>
  (await post<{ rows: ImportRow[] }>(companyId, "", selectionForm(selection, requestId))).rows;
