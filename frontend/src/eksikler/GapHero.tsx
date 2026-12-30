import type { CompanyGaps } from "../api/documentGaps";
import { Chip, Hero } from "../ui/Hero";

/** Kaç zorunlu belge yok, kaçının süresi dolmuş. Okunamayan firma varken "yok" denmez. */
export function GapHero({ companies }: { companies: CompanyGaps[] | undefined }) {
  const employees = companies?.flatMap((company) => company.employees) ?? [];
  const missing = employees.reduce((sum, employee) => sum + employee.missing.length, 0);
  const expired = employees.reduce((sum, employee) => sum + employee.expired.length, 0);
  const isComplete = companies?.every(({ available }) => available) && missing + expired === 0;
  return (
    <Hero
      title="Eksik belgeler"
      chips={companies && (
        <>
          {isComplete && <Chip icon="check">Dosyalar tamam</Chip>}
          {missing > 0 && <Chip icon="missing">{missing} eksik</Chip>}
          {expired > 0 && <Chip icon="alert">{expired} süresi dolmuş</Chip>}
        </>
      )}
    />
  );
}
