import type { BulkField, ImportChoices } from "../../api/employeeImport";
import { useEmployeeCodes } from "../../api/employees";
import { disabilityDegrees, exemptionAnswers, insuranceStatuses, statusFields } from "../../hesap/labels";
import { addMonths, formatMonth } from "../../puantaj/month";
import { today } from "../../ui/dates";
import { SelectField } from "../../ui/Field";
import { Section } from "../../ui/Section";
import { CodeSelect } from "../CodeSelect";
import { fieldsNamed } from "../fields";

const MONTHS_BACK = 24;

/** Gelecek aydan geriye doğru. */
const wageMonths = () => {
  const next = addMonths(today().slice(0, 7), 1);
  return Object.fromEntries(Array.from({ length: MONTHS_BACK + 2 }, (_, back) => addMonths(next, -back)).map((month) => [`${month}-01`, formatMonth(month)]));
};

type Props = {
  companyId: number;
  bulk: ImportChoices["bulk"];
  /** Dosyadan ücret alınıyor. */
  hasWage: boolean;
  disabled: boolean;
  onChange: (bulk: ImportChoices["bulk"]) => void;
};

/** Dosyanın söylemediği bilgiler, herkes için birden. Hiçbiri seçili gelmez: yanlış engellilik ya da sigorta bilgisi bordroyu bozar. */
export function ChoicesPanel({ companyId, bulk, hasWage, disabled, onChange }: Props) {
  const codes = useEmployeeCodes(companyId);
  const [workType] = fieldsNamed(["workType"]);
  const choose = (name: BulkField) => (value: string) => onChange({ ...bulk, [name]: value });
  const choice = (name: BulkField, label: string, options: Record<string, string>, hint?: string) => (
    <SelectField label={label} hint={hint} disabled={disabled} autoComplete="off" value={bulk[name] ?? ""} onChange={(event) => choose(name)(event.target.value)}>
      <option value="">Seçilmedi</option>
      {Object.entries(options).map(([value, text]) => <option key={value} value={value}>{text}</option>)}
    </SelectField>
  );

  return (
    <Section title="Dosyada yazmayanlar">
      {hasWage && (
        <div className="ez-grid">
          {choice("wageFrom", "Dosyadaki ücretin geçerli olduğu ilk ay", wageMonths(), "Kaydetmek için seçin. O aydan sonra işe girende giriş ayından başlar; kayıtlı ücretler değişmez.")}
        </div>
      )}
      <p className="ez-meta">Aşağıda seçtiğiniz, o bilgisi ne dosyada ne kartında yazan herkese uygulanır. Herkes için aynı değilse boş bırakın, sonra kartlarından yazın. Kartında başka bir sigorta durumu yazana (emekli, stajyer) sigorta ve vergi seçimleri yazılmaz.</p>
      <div className="ez-grid">
        {choice("workType", workType!.label, workType!.options!)}
        {choice("insurance", statusFields.insurance, insuranceStatuses, "Aralarında emekli ya da stajyer varsa boş bırakın.")}
        <CodeSelect label={statusFields.incentive} hint="Prim beyannamesindeki kanun numarası. Aralarında emekli varsa boş bırakın." value={bulk.incentive ?? ""} query={codes} list="incentives" onChange={choose("incentive")} />
        {choice("disability", statusFields.disability, disabilityDegrees, "Aralarında engelli çalışan varsa boş bırakın.")}
        {choice("appliesMinimumWageExemption", statusFields.appliesMinimumWageExemption, exemptionAnswers, "Aralarında başka işyerinde de çalışan varsa boş bırakın.")}
      </div>
    </Section>
  );
}
