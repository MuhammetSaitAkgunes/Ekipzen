import { useQuery, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { Folder as Owner } from "./documents";

export type DeductionType = "Enforcement" | "Alimony" | "PublicDebt";
export type GarnishmentStatus = "Open" | "Suspended" | "Closed";

/** Tarihler `2026-01-05`, oran `1/4` biçimindedir. */
export type GarnishmentCard = {
  office: string;
  fileNumber: string;
  creditor: string | null;
  /** Yazının özlük arşivindeki belgesi. */
  documentId: number | null;
  servedOn: string;
  deductionType: DeductionType;
  debtAmount: number | null;
  rate: string | null;
  monthlyAmount: number | null;
  status: GarnishmentStatus;
  closedOn: string | null;
};

/** Forma yazılan hali: boş kutu `null`, tutar ve belge numarası metindir. Eksiği ve yanlışı sunucu söyler. */
export type GarnishmentInput = Record<keyof GarnishmentCard, string | null>;

/** @property version Düzeltirken geri gönderilir; kayıt arada değiştiyse sunucu reddeder. */
export type Garnishment = { id: number; version: string; garnishment: GarnishmentCard };

const root = ({ companyId, employeeId }: Owner) => `/firmalar/${companyId}/personel/${employeeId}/icra`;
const listKey = ({ companyId, employeeId }: Owner) => ["garnishments", companyId, employeeId];

/** Önce kapanmamışlar kesinti sırasıyla, sonra kapananlar. */
export const useGarnishments = (owner: Owner) =>
  useQuery({
    queryKey: listKey(owner),
    queryFn: ({ signal }) => apiFetch<Garnishment[]>(root(owner), { signal }),
  });

/** @param requestId Form başına bir kez üretilir; yinelenen gönderim ikinci bir kayıt açmaz. */
export const createGarnishment = (owner: Owner, requestId: string, garnishment: GarnishmentInput) =>
  apiFetch<Garnishment>(root(owner), { method: "POST", body: { requestId, garnishment } });

export const updateGarnishment = (owner: Owner, { id, version }: Garnishment, garnishment: GarnishmentInput) =>
  apiFetch<Garnishment>(`${root(owner)}/${id}`, { method: "PUT", body: { version, garnishment } });

/** @param seen Ekranda görünen sıra; arada değiştiyse sunucu reddeder. */
export const reorderGarnishments = (owner: Owner, seen: number[], wanted: number[]) =>
  apiFetch<Garnishment[]>(`${root(owner)}/sira`, { method: "PUT", body: { seen, wanted } });

export const reloadGarnishments = (client: QueryClient, owner: Owner) =>
  client.invalidateQueries({ queryKey: listKey(owner) });
