import { downloadEmployeeFile, useFilePeople } from "../api/payrollFiles";
import type { Month } from "../api/timesheets";
import { MonthLoaded } from "../puantaj/MonthLoaded";
import { formatMonth } from "../puantaj/month";
import { Section } from "../ui/Section";
import { PeopleToFile } from "./PeopleToFile";

/** Personel kartlarının dosyası: programa yeni girenleri tanıtmak için. */
export function EmployeeFileSection({ companyId, format, month }: { companyId: number; format: string; month: Month }) {
  const people = useFilePeople(companyId, format, month);
  return (
    <Section title="Personel dosyası">
      <MonthLoaded query={people}>
        {(items) => (items.length === 0
          ? <p className="ez-hint" role="status">{formatMonth(month)} içinde çalışan personel yok.</p>
          : (
            <>
              <p className="ez-hint">{formatMonth(month)} içinde işe girenler seçili gelir. Ücret ve sigorta durumu bu ayınkidir.</p>
              <PeopleToFile
                companyId={companyId}
                file="Personel dosyası"
                people={items}
                download={(chosen) => downloadEmployeeFile(companyId, format, month, chosen)}
                reload={people.refetch}
              />
            </>
          ))}
      </MonthLoaded>
    </Section>
  );
}
