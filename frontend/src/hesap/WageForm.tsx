import { useState } from "react";
import { ApiError } from "../api/client";
import type { Wage, WageBasis, Wages } from "../api/pay";
import { useFocusedForm } from "../izin/useFocusedForm";
import { Button } from "../ui/Button";
import { Field, SelectField } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { parseMoney, toMoneyInput } from "../ui/money";
import { bases } from "./labels";
import { MonthField } from "./MonthField";
import { suggestStart } from "./starts";

type Props = {
  /** Düzeltilen ücret; yoksa yeni ücret açılır. */
  initial?: Wage;
  /** Kayıtlı ücretler. Net ya da brüt seçimi en yenisinden gelir. */
  written: Wages;
  save: (effectiveFrom: string, amount: string, basis: WageBasis) => Promise<void>;
  onLeave: () => void;
};

type Written = { effectiveFrom: string; amount: string; basis: WageBasis | "" };

// Net ile brüt karışırsa bütün tutarlar yanlış çıkar; ilk ücrette kişi kendisi seçer.
const startWith = ({ initial, written: { rehires, wages } }: Props): Written =>
  initial
    ? { effectiveFrom: initial.effectiveFrom, amount: toMoneyInput(initial.amount), basis: initial.basis }
    : { effectiveFrom: suggestStart(wages, rehires), amount: "", basis: wages[0]?.basis ?? "" };

/** @throws {ApiError} Eksik ya da okunamayan kutu varsa; altında görünür. */
const read = ({ amount, basis }: Written) => {
  const parsed = parseMoney(amount);
  if (parsed !== null && basis !== "") return { amount: parsed, basis };
  throw new ApiError(400, "Ücret okunamadı.", {
    errors: {
      ...(parsed === null && { Amount: ["Tutarı 45.000 ya da 45.000,50 gibi yazın."] }),
      ...(basis === "" && { Basis: ["Net mi brüt mü, seçin."] }),
    },
  });
};

export function WageForm(props: Props) {
  const { initial, save, onLeave } = props;
  const [written, setWritten] = useState(() => startWith(props));
  const change = (next: Partial<Written>) => setWritten((current) => ({ ...current, ...next }));
  const { busy, error, submit } = useSubmit(async () => {
    const { amount, basis } = read(written);
    await save(written.effectiveFrom, amount, basis);
  });
  const form = useFocusedForm(error);

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <p className="ez-hint">Kişinin tam ayda aldığı ücret; yol, yemek ve prim hariç. Zam gelince yeni bir ay ekleyin, eskisi geçmiş aylar için kalır.</p>
      <MonthField value={written.effectiveFrom} fixed={initial !== undefined} error={fieldError(error, "EffectiveFrom")} rehires={props.written.rehires} onChange={(effectiveFrom) => change({ effectiveFrom })} />
      <div className="ez-grid">
        <Field label="Aylık ücret (TL)" inputMode="decimal" autoComplete="off" value={written.amount} error={fieldError(error, "Amount")} onChange={(event) => change({ amount: event.target.value })} />
        <SelectField label="Net mi, brüt mü" value={written.basis} error={fieldError(error, "Basis")} onChange={(event) => change({ basis: event.target.value as WageBasis })}>
          {written.basis === "" && <option value="">Seçin</option>}
          {Object.entries(bases).map(([key, text]) => <option key={key} value={key}>{text}</option>)}
        </SelectField>
      </div>
      <FormError error={error} shown={["EffectiveFrom", "Amount", "Basis"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="secondary" onClick={onLeave}>{error?.status === 409 ? "Güncel ücretlere dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}
