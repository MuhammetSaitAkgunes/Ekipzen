import type { UseQueryResult } from "@tanstack/react-query";
import { useState } from "react";
import type { EmployeeCodes } from "../api/employees";
import type { DisabilityDegree, InsuranceStatus, PayrollStatus, PayrollStatusValues } from "../api/pay";
import { useFocusedForm } from "../izin/useFocusedForm";
import { CodeSelect } from "../personel/CodeSelect";
import { Button } from "../ui/Button";
import { SelectField } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { disabilityDegrees, exemptionAnswers, insuranceStatuses, statusFields } from "./labels";
import { MonthField, suggestMonth } from "./MonthField";

type Props = {
  /** Düzeltilen durum; yoksa yeni durum açılır. */
  initial?: PayrollStatus;
  /** Bu ay geçerli durum; çoğu zaman yalnız biri değiştiği için yeni durum onunla dolar. */
  previous?: PayrollStatus;
  codes: UseQueryResult<EmployeeCodes>;
  save: (effectiveFrom: string, values: PayrollStatusValues) => Promise<void>;
  onLeave: () => void;
};

type Name = keyof PayrollStatusValues;
type Written = Record<Name, string>;

const names = Object.keys(statusFields) as Name[];
const serverField = (name: Name) => `Values.${name[0]!.toUpperCase()}${name.slice(1)}`;

const toWritten = (values?: PayrollStatusValues | null) =>
  Object.fromEntries(names.map((name) => [name, String(values?.[name] ?? "")])) as Written;

const toValues = ({ insurance, incentive, disability, appliesMinimumWageExemption }: Written): PayrollStatusValues => ({
  insurance: (insurance || null) as InsuranceStatus | null,
  incentive: incentive || null,
  disability: (disability || null) as DisabilityDegree | null,
  appliesMinimumWageExemption: appliesMinimumWageExemption === "" ? null : appliesMinimumWageExemption === "true",
});

export function PayrollStatusForm({ initial, previous, codes, save, onLeave }: Props) {
  const [effectiveFrom, setEffectiveFrom] = useState(() => initial?.effectiveFrom ?? suggestMonth(previous !== undefined));
  const [written, setWritten] = useState(() => toWritten((initial ?? previous)?.values));
  const { busy, error, submit } = useSubmit(() => save(effectiveFrom, toValues(written)));
  const form = useFocusedForm(error);

  const bind = (name: Name) => ({
    label: statusFields[name],
    value: written[name],
    error: fieldError(error, serverField(name)),
    set: (value: string) => setWritten((current) => ({ ...current, [name]: value })),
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
      <MonthField value={effectiveFrom} fixed={initial !== undefined} error={fieldError(error, "EffectiveFrom")} onChange={setEffectiveFrom} />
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
