import { today } from "../ui/dates";
import { Field, SelectField } from "../ui/Field";
import { formatStart, startsMidMonth } from "./starts";

const YEARS_BACK = 10;
const months = Array.from({ length: 12 }, (_, index) => String(index + 1).padStart(2, "0"));
const monthName = new Intl.DateTimeFormat("tr-TR", { month: "long", timeZone: "UTC" });

/** @property value Ayın bir günü, `2026-11-01`; seçilince ilk günü gelir. @property fixed Kayıtlı bir değerin ayı değişmez. */
type Props = { value: string; fixed: boolean; error?: string; onChange: (value: string) => void };

/** Geçerli olduğu ilk ay. Tarayıcıların bir bölümü ay kutusunu (`type="month"`) çizmediği için iki seçim kutusudur. */
export function MonthField({ value, fixed, error, onChange }: Props) {
  if (fixed) {
    const unit = startsMidMonth(value) ? "gün" : "ay";
    return <Field label={`Geçerli olduğu ilk ${unit}`} readOnly value={formatStart(value)} hint="Yanlışsa bu kaydı silip yenisini ekleyin." error={error} />;
  }

  const [year = "", month = ""] = value.split("-");
  const nextYear = Number(today().slice(0, 4)) + 1;
  return (
    <div className="ez-grid">
      <SelectField label="Geçerli olduğu ilk ay" value={month} hint="Bu aydan önceki aylar değişmez." error={error} onChange={(event) => onChange(`${year}-${event.target.value}-01`)}>
        {months.map((option) => <option key={option} value={option}>{monthName.format(new Date(`2026-${option}-01T00:00:00Z`))}</option>)}
      </SelectField>
      <SelectField label="Yıl" value={year} onChange={(event) => onChange(`${event.target.value}-${month}-01`)}>
        {Array.from({ length: YEARS_BACK + 2 }, (_, index) => nextYear - index).map((option) => <option key={option} value={option}>{option}</option>)}
      </SelectField>
    </div>
  );
}
