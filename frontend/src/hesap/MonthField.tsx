import type { Rehire } from "../api/pay";
import { today } from "../ui/dates";
import { Field, SelectField } from "../ui/Field";
import { formatStart, rehiresWithin, startsMidMonth } from "./starts";

const YEARS_BACK = 10;
const months = Array.from({ length: 12 }, (_, index) => String(index + 1).padStart(2, "0"));
const monthName = new Intl.DateTimeFormat("tr-TR", { month: "long", timeZone: "UTC" });

/**
 * @property value Kaydın başladığı gün, `2026-11-01`.
 * @property fixed Kayıtlı bir değerin başlangıcı değişmez.
 * @property rehires Kişinin yeniden işe alınışları; firmanın kaydında boş.
 */
type Props = { value: string; fixed: boolean; error?: string; rehires: Rehire[]; onChange: (value: string) => void };

/**
 * Geçerli olduğu ilk ay; kişi o ay çıkıp yeniden girdiyse dönemi de seçilir. Tarayıcıların bir bölümü ay kutusunu
 * (`type="month"`) çizmediği için iki seçim kutusudur.
 */
export function MonthField({ value, fixed, error, rehires, onChange }: Props) {
  if (fixed) {
    const unit = startsMidMonth(value) ? "gün" : "ay";
    return <Field label={`Geçerli olduğu ilk ${unit}`} readOnly value={formatStart(value)} hint="Yanlışsa bu kaydı silip yenisini ekleyin." error={error} />;
  }

  const [year = "", month = ""] = value.split("-");
  const nextYear = Number(today().slice(0, 4)) + 1;
  const choose = (first: string) => onChange(rehiresWithin(rehires, first)[0]?.hiredOn ?? first);
  return (
    <>
      <div className="ez-grid">
        <SelectField label="Geçerli olduğu ilk ay" value={month} hint="Bu aydan önceki aylar değişmez." error={error} onChange={(event) => choose(`${year}-${event.target.value}-01`)}>
          {months.map((option) => <option key={option} value={option}>{monthName.format(new Date(`2026-${option}-01T00:00:00Z`))}</option>)}
        </SelectField>
        <SelectField label="Yıl" value={year} onChange={(event) => choose(`${event.target.value}-${month}-01`)}>
          {Array.from({ length: YEARS_BACK + 2 }, (_, index) => nextYear - index).map((option) => <option key={option} value={option}>{option}</option>)}
        </SelectField>
      </div>
      <PeriodSelect rehires={rehiresWithin(rehires, value)} value={value} onChange={onChange} />
    </>
  );
}

type PeriodProps = { rehires: Rehire[]; value: string; onChange: (day: string) => void };

/** Yalnız kişinin çıkıp yeniden girdiği ayda görünür: o ay iki dönemin ayrı kaydı vardır. */
function PeriodSelect({ rehires, value, onChange }: PeriodProps) {
  if (rehires.length === 0) return null;
  const month = `${value.slice(0, 7)}-01`;
  return (
    <SelectField label="Çalışma dönemi" hint="Kişi bu ay işten çıkıp yeniden girmiş." value={value} onChange={(event) => onChange(event.target.value)}>
      {rehires.map(({ hiredOn }) => <option key={hiredOn} value={hiredOn}>{formatStart(hiredOn)} girişli dönem</option>)}
      <option value={month}>Ay başında süren dönem</option>
    </SelectField>
  );
}
