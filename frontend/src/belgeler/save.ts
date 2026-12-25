import type { EmployeeDocument } from "../api/documents";

/** Formların kaydetme yolu. Kayıt sürerken bölümdeki öteki formlar açılamaz, sonunda liste yeniden okunur. */
export type Save = (work: () => Promise<EmployeeDocument>) => Promise<void>;
