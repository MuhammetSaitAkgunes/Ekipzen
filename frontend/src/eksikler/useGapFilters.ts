import { useSearchParams } from "react-router";
import type { AllGaps } from "../api/documentGaps";
import type { GapFilters } from "./gapFilters";

const kinds = ["eksik", "suresi-dolmus"] as const;
const staffs = ["calisan", "ayrilan"] as const;

/**
 * Süzgeçler adrestedir: personelin sayfasından geri dönünce ve sayfa yenilenince durur, bağlantı olarak
 * paylaşılabilir. Yalnız numara ve kod taşır, kişi adı taşımaz.
 */
export function useGapFilters({ companies, types }: AllGaps) {
  const [params, setParams] = useSearchParams();

  // Listede karşılığı olmayan değer yok sayılır; yoksa boş liste "eksik yok" diye okunurdu.
  const known = <T extends string>(name: string, values: readonly T[]): T | "" =>
    values.find((value) => value === params.get(name)) ?? "";

  const filters: GapFilters = {
    company: known("firma", companies.map((company) => String(company.id))),
    kind: known("durum", kinds),
    type: known("belge", types.map((type) => type.code)),
    staff: known("personel", staffs),
  };
  const page = Number(/^[1-9]\d{0,5}$/.exec(params.get("sayfa") ?? "")?.[0] ?? 1);

  const change = (name: string, value: string) =>
    setParams((current) => {
      const next = new URLSearchParams(current);
      if (name !== "sayfa") next.delete("sayfa");
      if (value) next.set(name, value);
      else next.delete(name);
      return next;
    }, { replace: true });

  return { filters, page, change };
}
