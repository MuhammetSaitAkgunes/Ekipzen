import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { EmployeeCard, NamedCode } from "./employees";
import type { PayrollStatusValues, WageBasis } from "./pay";

/** Dosyadaki bir sütunun karşılığı: karttaki bir alan, sigorta ve vergi durumu, ücret ya da ad ile soyadın birlikte durduğu sütun. */
export type ImportField = Capitalize<keyof EmployeeCard | keyof PayrollStatusValues> | "FullName" | "Wage" | "WageBasis" | "WageKind" | "IsMinimumWage";

/** @property example Sütundaki ilk değer; uzun numaraların yalnız sonu gelir. */
export type ImportColumn = { index: number; header: string | null; example: string | null; field: ImportField | null };

/** @property headerRow Başlıkların Excel'de görünen satırı. */
export type ImportColumns = { sheets: string[]; sheet: string; headerRow: number; columns: ImportColumn[] };

/** Sütun numarasına göre karşılığı; yazılmayan sütun aktarılmaz. */
export type Mapping = Record<number, ImportField>;

/** Önizlemede herkes için birden seçilenler; dosyada yazmayana uygulanır. `wageFrom`, dosyadaki ücretin geçerli olduğu ilk ay. */
export type BulkField = "wageFrom" | "workType" | keyof PayrollStatusValues;
/** @property surnameWords Tek sütundaki adın kaç kelimesi soyad, satır numarasına göre. Yazılmayanda son kelimedir. */
export type ImportChoices = { bulk: Partial<Record<BulkField, string>>; surnameWords: Record<number, number> };
export const noChoices: ImportChoices = { bulk: {}, surnameWords: {} };

export type ImportSelection = { file: Blob; sheet: string; headerRow: number; mapping: Mapping; choices: ImportChoices };
export type ImportIssue = { field: ImportField; message: string };

export type ImportRow = {
  row: number;
  /** Excel'de gizli ya da süzülmüş; dosyayı açan kişi bu satırı görmez. */
  isHidden: boolean;
  /** `Completing` ve `Completed`: firmada kayıtlı kişinin boş bilgileri dolacak ya da doldu. */
  status: "New" | "Added" | "Completing" | "Completed" | "Existing" | "Invalid";
  firstName: string | null;
  lastName: string | null;
  birthDate: string | null;
  hireDate: string | null;
  jobTitle: string | null;
  hasNationalId: boolean;
  /** Zaten kayıtlıysa kim olduğu; kesin değilse boş. */
  employeeId: number | null;
  /** Zaten kayıtlıysa nereden anlaşıldığı. */
  note: string | null;
  issues: ImportIssue[];
  /** Kodu okunan meslek, SGK listesindeki adıyla. */
  occupation: NamedCode | null;
  written: ImportField[];
  /** Kayıtlıdan farklı olduğu için alınmayan alanlar. */
  differences: ImportField[];
  wage: { effectiveFrom: string; amount: number; basis: WageBasis } | null;
  /** Satırın kaydedilmesini engellemeyen uyarılar. */
  notices: ImportIssue[];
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

const selectionForm = ({ file, sheet, headerRow, mapping, choices }: ImportSelection, requestId?: string) =>
  toForm(file, {
    sheet, headerRow, requestId,
    ...Object.fromEntries(Object.entries(mapping).map(([column, field]) => [`columns[${column}]`, field])),
    ...Object.fromEntries(Object.entries(choices.surnameWords).map(([row, count]) => [`surnameWords[${row}]`, count])),
    ...Object.fromEntries(Object.entries(choices.bulk).filter(([, value]) => value !== "")),
  });

const post = <T>(companyId: number, path: string, body: FormData) =>
  apiFetch<T>(`/firmalar/${companyId}/personel/aktarim${path}`, { method: "POST", body });

/** @param choice Yazılmazsa sayfayı ve başlık satırını sunucu bulur. */
export const readColumns = (companyId: number, file: Blob, choice: { sheet?: string; headerRow?: number } = {}) =>
  post<ImportColumns>(companyId, "/sutunlar", toForm(file, choice));

/** Hiçbir şey yazmaz. */
export const previewImport = async (companyId: number, selection: ImportSelection) =>
  (await post<{ rows: ImportRow[] }>(companyId, "/onizleme", selectionForm(selection))).rows;

/**
 * Seçim değiştikçe yenilenen önizleme; hiçbir şey yazmaz. Ad ve ücret taşıdığı için sayfa kapanınca bellekte kalmaz.
 * @param opened Sayfa açılırken eldeki satırlar ve onları getiren seçim.
 */
export const useImportPreview = (companyId: number, selection: ImportSelection, requestId: string, opened: { rows: ImportRow[]; choices: ImportChoices }) =>
  useQuery({
    queryKey: ["import-preview", companyId, requestId, selection.choices],
    queryFn: () => previewImport(companyId, selection),
    initialData: selection.choices === opened.choices ? opened.rows : undefined,
    placeholderData: keepPreviousData,
    staleTime: Infinity,
    gcTime: 0,
    retry: false,
  });

/** @param requestId Önizlemeyle birlikte üretilir; yinelenen gönderim kimseyi iki kez eklemez. */
export const importEmployees = async (companyId: number, selection: ImportSelection, requestId: string) =>
  (await post<{ rows: ImportRow[] }>(companyId, "", selectionForm(selection, requestId))).rows;
