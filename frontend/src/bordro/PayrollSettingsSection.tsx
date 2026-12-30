import { useState } from "react";
import type { PayTerm } from "../api/pay";
import {
  deletePayrollSettings, savePayrollSettings, usePayrollSettings, type EmployerDiscount, type MealPayment, type PayrollSettings,
} from "../api/payroll";
import type { Month } from "../api/timesheets";
import { MonthField } from "../hesap/MonthField";
import { TermList } from "../hesap/TermList";
import { useTermEditor } from "../hesap/useTermEditor";
import { useFocusedForm } from "../izin/useFocusedForm";
import { Button } from "../ui/Button";
import { SelectField } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { employerDiscounts, mealPayments } from "./labels";

type Term = PayrollSettings & PayTerm;

/** Firmanın bordroyu değiştiren iki seçimi. Aya göre geçerlidir; onaylı bordro kendi kopyasını taşır. */
export function PayrollSettingsSection({ companyId, month }: { companyId: number; month: Month }) {
  const settings = usePayrollSettings(companyId);
  const editor = useTermEditor<Term>(companyId);

  if (editor.isOpen) {
    const { initial } = editor;
    return (
      <Section title={initial ? "Bordro ayarını düzelt" : "Bordro ayarı ekle"}>
        <SettingsForm
          initial={initial ?? settings.data?.[0]}
          fixed={initial !== undefined}
          month={month}
          save={async (effectiveFrom, meal, discount) => {
            await savePayrollSettings(companyId, effectiveFrom, initial?.version ?? null, meal, discount);
            await editor.close("Bordro ayarı kaydedildi.");
          }}
          onLeave={() => void editor.close()}
        />
      </Section>
    );
  }

  return (
    <Section title="Bordro ayarları" actions={settings.data && <Button variant="soft" icon="plus" onClick={() => editor.open("new")}>Bordro ayarı ekle</Button>}>
      {editor.message && <Notice role="status"><p>{editor.message}</p></Notice>}
      <Loaded query={settings}>
        {(list) => (list.length === 0
          ? <p>Henüz seçilmedi. Yemek yardımının nasıl ödendiği ve işveren indirimi bilinmeden, bunların geçtiği bordrolar hesaplanmaz.</p>
          : (
            <TermList
              terms={markCurrent(list, month)}
              question="Bu ayar silinsin mi? Geçerli olduğu aylar bir önceki ayara döner."
              describe={({ mealPayment, employerDiscount }) => `Yemek yardımı: ${mealPayments[mealPayment]}. İşveren indirimi: ${employerDiscounts[employerDiscount]}.`}
              onEdit={editor.open}
              remove={async (term) => {
                await deletePayrollSettings(companyId, term);
                await editor.close("Bordro ayarı silindi.");
              }}
            />
          ))}
      </Loaded>
    </Section>
  );
}

/** Açık ayda geçerli olan işaretlenir. @param list En yenisi önce. */
const markCurrent = (list: PayrollSettings[], month: Month): Term[] => {
  const current = list.find(({ effectiveFrom }) => effectiveFrom <= `${month}-01`);
  return list.map((term) => ({ ...term, isCurrent: term === current }));
};

type FormProps = {
  /** Düzeltilen ya da yenisinin başladığı ayar. */
  initial?: PayrollSettings;
  fixed: boolean;
  month: Month;
  save: (effectiveFrom: string, meal: MealPayment | null, discount: EmployerDiscount | null) => Promise<void>;
  onLeave: () => void;
};

function SettingsForm({ initial, fixed, month, save, onLeave }: FormProps) {
  const [effectiveFrom, setEffectiveFrom] = useState(fixed ? initial!.effectiveFrom : `${month}-01`);
  const [meal, setMeal] = useState(initial?.mealPayment ?? null);
  const [discount, setDiscount] = useState(initial?.employerDiscount ?? null);
  const { busy, error, submit } = useSubmit(() => save(effectiveFrom, meal, discount));
  const form = useFocusedForm(error);
  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <MonthField value={effectiveFrom} fixed={fixed} error={fieldError(error, "EffectiveFrom")} rehires={[]} onChange={setEffectiveFrom} />
      <div className="ez-grid">
        <Choice label="Yemek yardımı nasıl ödeniyor" value={meal} options={mealPayments} error={fieldError(error, "MealPayment")} hint="Vergi ve prim istisnasını aşan kısım ikisinde farklı hesaplanır." onChange={setMeal} />
        <Choice label="İşveren indirimi" value={discount} options={employerDiscounts} error={fieldError(error, "EmployerDiscount")} hint="Kanun numarası 05510 olan personelde uygulanır. Emin değilseniz müşavirinize sorun." onChange={setDiscount} />
      </div>
      <FormError error={error} shown={["EffectiveFrom", "MealPayment", "EmployerDiscount"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="quiet" onClick={onLeave}>{error?.status === 409 ? "Güncel ayarlara dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}

type ChoiceProps<T extends string> = { label: string; hint: string; value: T | null; options: Record<T, string>; error?: string; onChange: (value: T) => void };

/** Seçilmemiş ayar varsayılan bir değerle gösterilmez; kişi kendisi seçer. */
const Choice = <T extends string>({ value, options, onChange, ...shared }: ChoiceProps<T>) => (
  <SelectField {...shared} value={value ?? ""} onChange={(event) => onChange(event.target.value as T)}>
    {value === null && <option value="">Seçin</option>}
    {Object.entries<string>(options).map(([key, text]) => <option key={key} value={key}>{text}</option>)}
  </SelectField>
);
