import { useState } from "react";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { formatPhone } from "./labels";

type Props = { number: string | null; save: (number: string) => Promise<void> };

/** Firmanın WhatsApp numarası: yazılıysa gösterilir, istenirse değiştirilir. Boş kaydedilirse silinir. */
export function NumberForm({ number, save }: Props) {
  const [text, setText] = useState<string>();
  const { busy, error, submit } = useSubmit(async () => {
    await save(text!);
    setText(undefined);
  });

  if (text === undefined) {
    return (
      <p>
        WhatsApp: {number ? formatPhone(number) : "numara yazılmamış"}{" "}
        <button type="button" className="ez-link" onClick={() => setText(number ? formatPhone(number) : "")}>{number ? "Değiştir" : "Numara ekle"}</button>
      </p>
    );
  }
  return (
    <form className="ez-panel" onSubmit={submit}>
      <Field
        label="Firmanın WhatsApp numarası"
        type="tel"
        autoComplete="off"
        maxLength={32}
        required={!number}
        hint={`Hatırlatmalar bu tek numaraya hazırlanır. Yabancı numarayı + ve ülke koduyla yazın.${number ? " Silmek için boş bırakın." : ""}`}
        value={text}
        error={fieldError(error, "Number")}
        onChange={(event) => setText(event.target.value)}
      />
      <FormError error={error} shown={["Number"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>Numarayı kaydet</Button>
        <Button variant="secondary" disabled={busy} onClick={() => setText(undefined)}>Vazgeç</Button>
      </div>
    </form>
  );
}
