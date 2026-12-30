import type { DocumentCategory, DocumentType, EmployeeDocument } from "../api/documents";
import { daysBetween } from "../ui/dates";

/** Son tarihine bu kadar gün kalan belge yaklaşan sayılır; hatırlatma da o gün gider. */
const SOON_DAYS = 30;

export type DocumentState = "expired" | "soon" | "fine";
export type Filed = { document: EmployeeDocument; type: DocumentType; state: DocumentState };

/** @property required Dosyada bulunması gereken tür sayısı. @property complete Onlardan bulunan ve süresi geçmemiş olanlar. */
export type Shelf = { missing: DocumentType[]; filed: Filed[]; required: number; complete: number };

const lastDate = (item: EmployeeDocument) => item.document.expiresOn ?? "";

/** Sunucunun eksik belge listesiyle aynı kural: süresi izlenen belge en ileri tarihlisidir, ondan sonra yüklenen tarihsizi yenisi sayılır. */
const currentOf = (sameType: EmployeeDocument[]) => {
  const latest = sameType.filter(lastDate).toSorted((a, b) => lastDate(b).localeCompare(lastDate(a)) || b.id - a.id)[0];
  return latest && !sameType.some((item) => !lastDate(item) && item.id > latest.id) ? latest : undefined;
};

const stateOn = (day: string, item: EmployeeDocument): DocumentState => {
  if (!lastDate(item)) return "fine";
  if (lastDate(item) < day) return "expired";
  return daysBetween(day, lastDate(item)) <= SOON_DAYS ? "soon" : "fine";
};

const urgency: Record<DocumentState, number> = { expired: 0, soon: 1, fine: 2 };

/**
 * Personelin dosyası karttaki sırasıyla: önce süresi dolan, sonra yaklaşan, sonra ötekiler katalog sırasında.
 * @param documents Geri çekilmemiş belgeler. @param hasLeft Ayrılanın belgesi yenilenemez, süresi uyarı sayılmaz.
 */
export const arrange = (categories: DocumentCategory[], documents: EmployeeDocument[], hasLeft: boolean, day: string): Shelf => {
  const ofType = (code: string) => documents.filter((item) => item.document.type === code);
  const types = categories.flatMap((category) => category.types);
  const required = types.filter(({ requirement }) => requirement === "Always" || (hasLeft && requirement === "AfterTermination"));

  const file = (type: DocumentType): Filed[] => {
    const sameType = ofType(type.code);
    const current = currentOf(sameType);
    // Zorunlu olmayan türde belgeler birbirinin yenisi olmayabilir; hiçbiri susturulmaz.
    const isWatched = (item: EmployeeDocument) => !hasLeft && (type.requirement === "Optional" || item === current);
    return sameType.map((document) => ({ document, type, state: isWatched(document) ? stateOn(day, document) : "fine" }));
  };
  const filed = types.flatMap(file).toSorted((a, b) => urgency[a.state] - urgency[b.state]);
  const missing = required.filter(({ code }) => ofType(code).length === 0);
  const expired = required.filter(({ code }) => filed.some(({ type, state }) => type.code === code && state === "expired"));

  return { missing, filed, required: required.length, complete: required.length - missing.length - expired.length };
};
