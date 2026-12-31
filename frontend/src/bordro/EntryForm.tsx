import { useState } from "react";
import type { GarnishmentDebt, MonthlyEntry, WrittenEntry } from "../api/payroll";
import { useFocusedForm } from "../izin/useFocusedForm";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { formatMoney, toMoneyInput } from "../ui/money";
import { Sums } from "../ui/Sums";
import { readAmounts } from "./amounts";

type Name = Exclude<keyof MonthlyEntry, "paidDebts" | "taxBasesFromStatement">;

const fields: Record<Name, { label: string; hint: string }> = {
  bonus: { label: "İkramiye ve prim (TL)", hint: "Yalnız bu ay ödenen." },
  transportAllowance: { label: "Yol parası (TL)", hint: "Nakit ödenen." },
  otherEarnings: { label: "Öteki ödemeler (TL)", hint: "Bütünüyle vergi ve prime tabi olanlar." },
  otherDeductions: { label: "Avans ve öteki kesintiler (TL)", hint: "Netten düşülür. İcra buraya yazılmaz, kendiliğinden gelir." },
  taxBaseBefore: { label: "Önceki aylardan birikmiş vergi matrahı (TL)", hint: "Önceki ayın bordrosu Ekipzen'de onaylı değilse, müşavirin programındaki yıl içi matrah. Bu ayınki hariç." },
  minimumWageTaxBaseBefore: { label: "Önceki aylardan birikmiş istisna matrahı (TL)", hint: "Asgari ücret istisnasının yıl içinde birikmiş matrahı. Öncekiyle birlikte yazılır." },
};
const names = Object.keys(fields) as Name[];
const zeroWhenEmpty: Name[] = ["bonus", "transportAllowance", "otherEarnings", "otherDeductions"];

const serverField = (name: string) => `Values.${name[0]!.toUpperCase()}${name.slice(1)}`;
const debtField = (id: number) => `debt-${id}`;
const debtLabel = ({ office, fileNumber }: GarnishmentDebt) => `${office} ${fileNumber}, önce kesilen (TL)`;

const toTexts = (values: MonthlyEntry, debts: GarnishmentDebt[]): Record<string, string> => ({
  ...Object.fromEntries(names.map((name) => [name, values[name] === 0 && zeroWhenEmpty.includes(name) ? "" : toMoneyInput(values[name])])),
  ...Object.fromEntries(debts.map(({ garnishmentId: id }) => [debtField(id), toMoneyInput(values.paidDebts.find((paid) => paid.garnishmentId === id)?.amount ?? null)])),
});

type Props = { values: MonthlyEntry; debts: GarnishmentDebt[]; save: (values: WrittenEntry) => Promise<void>; onLeave: () => void };

/** Kişinin bu aya özel, puantajdan ve karttan çıkmayan girdileri. */
export function EntryForm({ values, debts, save, onLeave }: Props) {
  const [texts, setTexts] = useState(() => toTexts(values, debts));
  const { busy, error, submit } = useSubmit(async () => {
    const amounts = readAmounts(texts);
    await save({
      ...(Object.fromEntries(names.map((name) => [name, amounts[name] ?? (zeroWhenEmpty.includes(name) ? "0" : null)])) as Record<Name, string>),
      paidDebts: [
        // Listede olmayan dosya sonradan kapanmıştır; yazılmış toplamı kaybolmamalı.
        ...values.paidDebts.filter((paid) => debts.every(({ garnishmentId }) => garnishmentId !== paid.garnishmentId)).map(({ garnishmentId, amount }) => ({ garnishmentId, amount: String(amount) })),
        ...debts.flatMap(({ garnishmentId }) => { const amount = amounts[debtField(garnishmentId)]; return amount ? [{ garnishmentId, amount }] : []; }),
      ],
    });
  });
  const form = useFocusedForm(error);
  const box = (name: string, label: string, hint: string) => (
    <Field key={name} label={label} hint={hint} inputMode="decimal" autoComplete="off" value={texts[name]} error={fieldError(error, name) ?? fieldError(error, serverField(name))} onChange={(event) => setTexts({ ...texts, [name]: event.target.value })} />
  );

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <p className="ez-meta">Kişinin ücreti netse ödemeleri net, brütse brüt yazın. Bilmediğiniz matrahı boş bırakın; gerekiyorsa bordro neden hesaplanamadığını söyler.</p>
      <div className="ez-grid">
        {names.map((name) => box(name, fields[name].label, fields[name].hint))}
        {debts.map((debt) => box(debtField(debt.garnishmentId), debtLabel(debt), "Bu aydan önce bu dosyanın borcuna sayılan toplam. Hiç kesilmediyse 0."))}
      </div>
      <FormError error={error} shown={[...Object.keys(texts), ...names.map(serverField)]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="quiet" onClick={onLeave}>{error?.status === 409 ? "Güncel girdilere dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}

export function EntrySummary({ values, debts }: { values: MonthlyEntry; debts: GarnishmentDebt[] }) {
  const written = [
    ...names.flatMap((name) => { const amount = values[name]; return amount === null || (amount === 0 && zeroWhenEmpty.includes(name)) ? [] : [{ label: fields[name].label, amount }]; }),
    ...debts.flatMap((debt) => values.paidDebts.filter((paid) => paid.garnishmentId === debt.garnishmentId).map(({ amount }) => ({ label: debtLabel(debt), amount }))),
  ];
  if (written.length === 0) return <p>Bu aya özel girdi yok: ikramiye, yol parası, avans, birikmiş vergi matrahı.</p>;
  return (
    <>
      <Sums rows={written.map(({ label, amount }) => [label.replace(" (TL)", ""), formatMoney(amount)])} />
      {values.taxBasesFromStatement && <p className="ez-meta">İki matrahı siz yazmadınız: vergi matrahı müşavirin dosyasından geldi, istisna matrahını Ekipzen hesapladı. Yanlışsa düzeltin; düzelttiğinizi yeni dosya değiştirmez.</p>}
    </>
  );
}
