import { useState } from "react";
import { ApiError } from "../api/client";
import type { PayItem, PayItemInfo, PayRule, PayRules } from "../api/pay";
import { useFocusedForm } from "../izin/useFocusedForm";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { parseMoney } from "../ui/money";
import { describeLaw, formatNumber, itemNames, payItems } from "./labels";
import { MonthField } from "./MonthField";
import { suggestStart } from "./starts";

type Texts = Partial<Record<PayItem, string>>;
type Values = { item: PayItem; value: string }[];

type Props = {
  items: PayItemInfo[];
  /** Düzeltilen kural; yoksa yeni kural açılır. */
  initial?: PayRule;
  /** Kayıtlı kurallar, en yenisi önce. */
  written: PayRules;
  /** Boş bırakılan kalemin döndüğü yer: "firmanın değerlerine". */
  above: string;
  save: (effectiveFrom: string, values: Values) => Promise<void>;
  onLeave: () => void;
};

/**
 * Seçilen ayda geçerli kural. Yeni kural onun yerine geçer; değerleriyle dolu açılmasa öteki kalemler sessizce düşerdi.
 * Kişinin önceki çalışma döneminin kuralı süren döneme taşınmaz.
 */
const inForce = ({ rules, contractStart }: PayRules, month: string) =>
  rules.find(({ effectiveFrom }) => effectiveFrom <= month && (month < contractStart || effectiveFrom >= contractStart));

const toTexts = (rule?: PayRule): Texts => Object.fromEntries((rule?.values ?? []).map(({ item, value }) => [item, formatNumber(value)]));

/** @throws {ApiError} Sayı okunamıyorsa; kutusunun altında görünür. */
const toValues = (texts: Texts): Values => {
  const written = itemNames.filter((item) => texts[item]?.trim()).map((item) => ({ item, value: parseMoney(texts[item]!) }));
  const unreadable = written.filter(({ value }) => value === null);
  if (unreadable.length > 0) {
    throw new ApiError(400, "Değer okunamadı.", { errors: Object.fromEntries(unreadable.map(({ item }) => [item, ["1,5 ya da 200 gibi yazın."]])) });
  }
  return written as Values;
};

export function PayRuleForm({ items, initial, written, above, save, onLeave }: Props) {
  const [effectiveFrom, setEffectiveFrom] = useState(
    initial?.effectiveFrom ?? suggestStart(written.rules.some(({ isCurrent }) => isCurrent), written.contractStart),
  );
  // Yalnız kişinin yazdığı kutular tutulur; dokunulmayanlar seçilen ayı izler.
  const [typed, setTyped] = useState<Texts>({});
  const texts = { ...toTexts(initial ?? inForce(written, effectiveFrom)), ...typed };
  const { busy, error, submit } = useSubmit(() => save(effectiveFrom, toValues(texts)));
  const form = useFocusedForm(error);

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <p className="ez-hint">Yalnız farklı olan kalemi yazın. Boş bıraktığınız kalem {above} döner.</p>
      <MonthField value={effectiveFrom} fixed={initial !== undefined} error={fieldError(error, "EffectiveFrom")} onChange={setEffectiveFrom} />
      <div className="ez-grid">
        {items.map((info) => (
          <Field
            key={info.item}
            label={payItems[info.item].name}
            inputMode="decimal"
            autoComplete="off"
            hint={`${payItems[info.item].hint} ${describeLaw(info)}`.trim()}
            value={texts[info.item] ?? ""}
            error={fieldError(error, info.item)}
            onChange={(event) => setTyped((current) => ({ ...current, [info.item]: event.target.value }))}
          />
        ))}
      </div>
      <FormError error={error} shown={["EffectiveFrom", ...itemNames]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="secondary" onClick={onLeave}>{error?.status === 409 ? "Güncel kurallara dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}
