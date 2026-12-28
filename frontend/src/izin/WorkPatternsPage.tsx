import { useState } from "react";
import { useHolidays } from "../api/leaves";
import { useOpenCompany } from "../firma/CompanyFrame";
import { Badge } from "../ui/Badge";
import { formatDate, today } from "../ui/dates";
import { SelectField } from "../ui/Field";
import { Loaded } from "../ui/Loaded";
import { Section } from "../ui/Section";
import { WorkPatternSection } from "./WorkPatternSection";

export function WorkPatternsPage() {
  const { id: companyId } = useOpenCompany();
  return (
    <>
      <h1>Çalışma düzeni</h1>
      <WorkPatternSection owner={{ companyId }} title="Firmanın düzeni" empty="Henüz çalışma düzeni yok. Yıllık izinler buna göre sayılır, önce onu ekleyin." />
      <Holidays companyId={companyId} />
    </>
  );
}

function Holidays({ companyId }: { companyId: number }) {
  const thisYear = Number(today().slice(0, 4));
  const [year, setYear] = useState(thisYear);
  const holidays = useHolidays(companyId, year);
  return (
    <Section title="Resmî tatiller">
      <SelectField label="Yıl" value={year} onChange={(event) => setYear(Number(event.target.value))}>
        {[thisYear - 1, thisYear, thisYear + 1].map((option) => <option key={option} value={option}>{option}</option>)}
      </SelectField>
      <Loaded query={holidays}>
        {(list) => (list.length === 0
          ? <p className="ez-hint">Bu yılın takvimi henüz yok.</p>
          : (
            <ul className="ez-files">
              {list.map(({ date, name, isHalfDay }) => (
                <li key={date}>{formatDate(date)}: {name} {isHalfDay && <Badge>Öğleden sonra</Badge>}</li>
              ))}
            </ul>
          ))}
      </Loaded>
    </Section>
  );
}
