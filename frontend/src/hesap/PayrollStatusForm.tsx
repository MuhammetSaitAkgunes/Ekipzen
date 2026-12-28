import type { UseQueryResult } from "@tanstack/react-query";
import { useState } from "react";
import type { EmployeeCodes } from "../api/employees";
import type { DisabilityDegree, InsuranceStatus, PayrollStatus, PayrollStatuses, PayrollStatusValues, Rehire } from "../api/pay";
import { useFocusedForm } from "../izin/useFocusedForm";
import { CodeSelect } from "../personel/CodeSelect";
import { Button } from "../ui/Button";
import { SelectField } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { disabilityDegrees, exemptionAnswers, insuranceStatuses, statusFields } from "./labels";
import { MonthField } from "./MonthField";
import { firstStart, formatStart, inForceOn, rehiresWithin, suggestStart } from "./starts";

type Props = {
  /** Düzeltilen durum; yoksa yeni durum açılır. */
  initial?: PayrollStatus;
  /** Kayıtlı durumlar. Çoğu zaman tek alan değiştiği için yeni durum, seçilen günde geçerli olanla dolar. */
  written: PayrollStatuses;
  codes: UseQueryResult<EmployeeCodes>;
  save: (effectiveFrom: string, values: PayrollStatusValues) => Promise<void>;
  onLeave: () => void;
};

type Name = keyof PayrollStatusValues;
type Texts = Record<Name, string>;

const names = Object.keys(statusFields) as Name[];
const serverField = (name: Name) => `Values.${name[0]!.toUpperCase()}${name.slice(1)}`;

const toTexts = (values?: PayrollStatusValues | null) =>
  Object.fromEntries(names.map((name) => [name, String(values?.[name] ?? "")])) as Texts;

const toValues = ({ insurance, incentive, disability, appliesMinimumWageExemption }: Texts): PayrollStatusValues => ({
  insurance: (insurance || null) as InsuranceStatus | null,
  incentive: incentive || null,
  disability: (disability || null) as DisabilityDegree | null,
  appliesMinimumWageExemption: appliesMinimumWageExemption === "" ? null : appliesMinimumWageExemption === "true",
});

const suggest = ({ rehires, statuses }: PayrollStatuses) =>
  suggestStart(statuses.some(({ isCurrent }) => isCurrent), rehires[0] && firstStart(rehires[0]));

export function PayrollStatusForm({ initial, written, codes, save, onLeave }: Props) {
  const [effectiveFrom, setEffectiveFrom] = useState(() => initial?.effectiveFrom ?? suggest(written));
  // Yalnız kişinin seçtikleri tutulur; dokunulmayan alan seçilen günü izler.
  const [chosen, setChosen] = useState<Partial<Texts>>({});
  const texts = { ...toTexts((initial ?? inForceOn(written, effectiveFrom))?.values), ...chosen };
  const { busy, error, submit } = useSubmit(() => save(effectiveFrom, toValues(texts)));
  const form = useFocusedForm(error);

  const bind = (name: Name) => ({
    label: statusFields[name],
    value: texts[name],
    error: fieldError(error, serverField(name)),
    set: (value: string) => setChosen((current) => ({ ...current, [name]: value })),
  });
  const choice = (name: Name, options: Record<string, string>, hint?: string) => {
    const { set, ...shared } = bind(name);
    return (
      <SelectField {...shared} hint={hint} autoComplete="off" onChange={(event) => set(event.target.value)}>
        <option value="">Seçilmedi</option>
        {Object.entries(options).map(([key, text]) => <option key={key} value={key}>{text}</option>)}
      </SelectField>
    );
  };
  const { set: setIncentive, ...incentive } = bind("incentive");

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <p className="ez-hint">Bilmediğinizi boş bırakın. Durum değişince yeni bir ay ekleyin, eskisi geçmiş aylar için kalır.</p>
      <MonthField
        value={effectiveFrom}
        fixed={initial !== undefined}
        error={fieldError(error, "EffectiveFrom")}
        onChange={(month) => setEffectiveFrom(rehiresWithin(written.rehires, month)[0]?.hiredOn ?? month)}
      />
      {!initial && <PeriodSelect rehires={rehiresWithin(written.rehires, effectiveFrom)} value={effectiveFrom} onChange={setEffectiveFrom} />}
      <div className="ez-grid">
        {choice("insurance", insuranceStatuses)}
        <CodeSelect {...incentive} query={codes} list="incentives" hint="Prim beyannamesindeki kanun numarası." onChange={setIncentive} />
        {choice("disability", disabilityDegrees, "Vergi indirimi için Gelir İdaresi'nin yazısındaki derece.")}
        {choice("appliesMinimumWageExemption", exemptionAnswers, "Birden çok işyerinden ücret alanda yalnız en yüksek ücrete uygulanır.")}
      </div>
      <FormError error={error} shown={["EffectiveFrom", ...names.map(serverField)]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="secondary" onClick={onLeave}>{error?.status === 409 ? "Güncel duruma dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}

type PeriodProps = { rehires: Rehire[]; value: string; onChange: (day: string) => void };

/** Yalnız kişinin çıkıp yeniden girdiği ayda görünür: o ay iki dönemin ayrı durumu vardır. */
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
