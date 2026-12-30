import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { formatPhone } from "./labels";

/** @property text Kutudaki yazı; kutu kapalıyken boş. */
type Props = { number: string | null; text: string | undefined; setText: (text?: string) => void; save: (number: string) => Promise<void> };

/** Firmanın WhatsApp numarası: yazılıysa gösterilir, istenirse değiştirilir. Boş kaydedilirse silinir. */
export function NumberForm({ number, text, setText, save }: Props) {
  const { busy, error, submit } = useSubmit(async () => {
    await save(text!);
    setText();
  });

  if (text === undefined) {
    return (
      <p className="ez-inline">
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
        hint={`WhatsApp hatırlatmaları bu tek numaraya hazırlanır. Yabancı numarayı + ve ülke koduyla yazın.${number ? " Silmek için boş bırakın." : ""}`}
        value={text}
        error={fieldError(error, "Number")}
        onChange={(event) => setText(event.target.value)}
      />
      <FormError error={error} shown={["Number"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>Numarayı kaydet</Button>
        <Button variant="quiet" disabled={busy} onClick={() => setText()}>Vazgeç</Button>
      </div>
    </form>
  );
}
