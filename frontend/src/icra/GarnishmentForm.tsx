import { useEffect, useRef, useState } from "react";
import { isOutcomeUnknown, type ApiError } from "../api/client";
import type { Garnishment, GarnishmentCard, GarnishmentInput } from "../api/garnishments";
import { Button } from "../ui/Button";
import { Field, SelectField } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { deductionTypes, emptyValues, serverField, statuses, toInput, toValues, type Name, type Values } from "./fields";

type Props = {
  initial?: GarnishmentCard;
  save: (input: GarnishmentInput) => Promise<Garnishment>;
  onSaved: () => Promise<void>;
  /** Vazgeçince ya da kayıt başkasınca değiştirilmişse listeye döner. */
  onLeave: () => void;
};

const names = Object.keys(emptyValues) as Name[];

/** Ekleme ve düzeltmenin ortak formu. Kuralları sunucu denetler; hatalar kutuların altında görünür. */
export function GarnishmentForm({ initial, save, onSaved, onLeave }: Props) {
  const [values, setValues] = useState(() => (initial ? toValues(initial) : emptyValues));
  const form = useRef<HTMLFormElement>(null);
  const { busy, error, submit } = useSubmit(async () => {
    await save(toInput(values));
    await onSaved();
  });

  // Form, basılan düğmenin yerini alır; klavye ve ekran okuyucu sayfanın başına düşmemeli.
  useEffect(() => form.current?.querySelector<HTMLElement>("input")?.focus(), []);
  useEffect(() => {
    if (error) form.current?.querySelector<HTMLElement>("[aria-invalid]")?.focus();
  }, [error]);

  const bind = (name: Name) => ({
    value: values[name],
    error: fieldError(error, serverField(name)),
    autoComplete: "off",
    onChange: (event: { target: { value: string } }) => {
      const { value } = event.target;
      setValues((current): Values => ({ ...current, [name]: value }));
    },
  });

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <div className="ez-grid">
        <Field label="İcra dairesi ya da kurum" required {...bind("office")} />
        <Field label="Dosya no" required {...bind("fileNumber")} />
        <Field label="Alacaklı" {...bind("creditor")} />
        <Field label="Tebliğ tarihi" type="date" required hint="Yazının size ulaştığı gün." {...bind("servedOn")} />
        <SelectField label="Kesinti türü" required {...bind("deductionType")}>
          <option value="">Seçilmedi</option>
          <Options of={deductionTypes} />
        </SelectField>
        <Field label="Borç tutarı (TL)" inputMode="decimal" hint="48.250,75 gibi. Nafakada boş kalabilir." {...bind("debtAmount")} />
        <Field label="Kesinti oranı" hint="Yazıdaki gibi: 1/4 ya da %25." {...bind("rate")} />
        <Field label="Aylık sabit kesinti (TL)" inputMode="decimal" hint="Yazı her ay sabit tutar istiyorsa." {...bind("monthlyAmount")} />
        <SelectField label="Durum" required {...bind("status")}>
          <Options of={statuses} />
        </SelectField>
        {values.status === "Closed" && <Field label="Kapanış tarihi" type="date" required {...bind("closedOn")} />}
      </div>
      <SaveError error={error} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="secondary" onClick={onLeave}>{error?.status === 409 ? "Güncel listeye dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}

const Options = ({ of }: { of: Record<string, string> }) =>
  Object.entries(of).map(([key, text]) => <option key={key} value={key}>{text}</option>);

function SaveError({ error }: { error: ApiError | undefined }) {
  if (error && isOutcomeUnknown(error)) {
    return (
      <p className="ez-form-error" role="alert">
        {error.message} Kaydın yazılıp yazılmadığı belli değil. Bilgileri değiştirmeden yeniden Kaydet'e basın; ikinci bir kayıt oluşmaz.
      </p>
    );
  }
  return <FormError error={error} shown={names.map(serverField)} />;
}
