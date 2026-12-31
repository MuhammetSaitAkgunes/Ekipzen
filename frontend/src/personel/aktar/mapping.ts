import type { ImportColumn, ImportField, Mapping } from "../../api/employeeImport";
import { statusFields } from "../../hesap/labels";
import { cardSections } from "../fields";

const FULL_NAME: ImportField = "FullName";
const separateNames: ImportField[] = ["FirstName", "LastName"];

const wageFields = { wage: "Aylık ücret", wageBasis: "Net/brüt", wageKind: "Ücret türü", isMinimumWage: "Asgari ücretli" };

/** Seçilebilecek karşılıklar, karttaki sırayla. */
export const importFields: { name: ImportField; label: string }[] = [
  { name: FULL_NAME, label: "Ad soyad (tek sütun)" },
  ...[...cardSections.flatMap(({ fields }) => fields.map(({ name, label }) => [name, label] as const)), ...Object.entries({ ...statusFields, ...wageFields })]
    .map(([name, label]) => ({ name: `${name[0]!.toUpperCase()}${name.slice(1)}` as ImportField, label })),
];

export const labelOf = (field: ImportField) => importFields.find(({ name }) => name === field)?.label ?? field;

export const recognized = (columns: ImportColumn[]): Mapping =>
  Object.fromEntries(columns.flatMap(({ index, field }) => (field ? [[index, field]] : [])));

/** Bir alan tek sütundan gelir: başka sütundaki seçim kalkar. Ad soyad birlikte seçilince ayrı olanlar da. */
export const assign = (mapping: Mapping, column: number, field: ImportField | null): Mapping => {
  const conflicts = field === FULL_NAME ? separateNames : field && separateNames.includes(field) ? [FULL_NAME] : [];
  const kept = Object.entries(mapping).filter(([index, other]) =>
    Number(index) !== column && other !== field && !conflicts.includes(other));
  return Object.fromEntries(field ? [...kept, [column, field]] : kept);
};

/** Dosyadan ücret alınıyor; geçerli olduğu ay seçilmeden kaydedilemez. */
export const hasWage = (mapping: Mapping) => Object.values(mapping).some((field) => field === "Wage" || field === "IsMinimumWage");

/** Bunlar olmadan hiçbir satır kaydedilemez. */
export const missingFields = (mapping: Mapping) => {
  const chosen = Object.values(mapping);
  const names = chosen.includes(FULL_NAME) ? [] : separateNames;
  return [...names, "HireDate" as const].filter((field) => !chosen.includes(field)).map(labelOf);
};
