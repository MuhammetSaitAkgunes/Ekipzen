import { useState } from "react";
import { useHolidays } from "../api/leaves";
import { useOpenCompany } from "../firma/CompanyFrame";
import { Badge } from "../ui/Badge";
import { formatDate, today } from "../ui/dates";
import { SelectField } from "../ui/Field";
import { Hero } from "../ui/Hero";
import { Icon } from "../ui/Icon";
import { Loaded } from "../ui/Loaded";
import { Section } from "../ui/Section";
import { WorkPatternSection } from "./WorkPatternSection";

export function WorkPatternsPage() {
  const { id: companyId } = useOpenCompany();
  return (
    <>
      <Hero title="Çalışma düzeni" help={<p>Puantaj ve yıllık izinler bu haftaya göre sayılır. Günleri farklı olan personelin düzeni kendi kartından girilir.</p>} />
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
          ? <p>Bu yılın takvimi henüz yok.</p>
          : (
            <ul className="ez-dates">
              {list.map(({ date, name, isHalfDay }) => (
                <li key={date}><Icon name="star" /><div><span>{formatDate(date)}: {name}</span> {isHalfDay && <Badge icon="clock">Öğleden sonra</Badge>}</div></li>
              ))}
            </ul>
          ))}
      </Loaded>
    </Section>
  );
}
