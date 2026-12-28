import { useState } from "react";
import { ApiError, isOutcomeUnknown } from "../api/client";
import type { MovementKind } from "../api/leaves";
import { Button } from "../ui/Button";
import { today } from "../ui/dates";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { parseDays } from "./fields";
import { useFocusedForm } from "./useFocusedForm";

export type Movement = { kind: MovementKind; date: string | null; days: number | null; note: string | null };
type Props = { kind: "Opening" | "Adjustment"; save: (movement: Movement) => Promise<void>; onLeave: () => void };

const texts = {
  Opening: {
    intro: "Ekipzen'den önceki izinlerin sonucu. Yazdığınız günün sonunda kişinin kaç gün izni kaldığını girin; sonraki yılların hakkı kendiliğinden eklenir.",
    date: "Bakiyenin ait olduğu gün",
    days: "Kalan gün",
    daysHint: "12 ya da 7,5 gibi. Fazla kullandıysa eksi yazın.",
    noteHint: "İsteğe bağlı.",
  },
  Adjustment: {
    intro: "Sözleşmenin verdiği fazla izin, ayrılırken ücreti ödenen izin ya da yanlış yazılmış açılış için.",
    date: "Tarih",
    days: "Eklenecek ya da düşülecek gün",
    daysHint: "Eklemek için 2, düşmek için -2 gibi.",
    noteHint: "Neden düzeltildiği defterde görünür.",
  },
};

/** @throws {ApiError} Gün okunamıyorsa; kutusunun altında görünür. */
const readDays = (text: string) => {
  const days = parseDays(text);
  if (days === null) throw new ApiError(400, "Gün okunamadı.", { errors: { "Movement.Days": ["Günü 12 ya da 7,5 gibi yazın."] } });
  return days;
};

/** Açılış bakiyesi ya da elle düzeltme. */
export function MovementForm({ kind, save, onLeave }: Props) {
  const [date, setDate] = useState("");
  const [days, setDays] = useState("");
  const [note, setNote] = useState("");
  const { busy, error, submit } = useSubmit(async () => save({ kind, date: date || null, days: readDays(days), note: note.trim() || null }));
  const form = useFocusedForm(error);
  const text = texts[kind];

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <p className="ez-hint">{text.intro}</p>
      <div className="ez-grid">
        <Field label={text.date} type="date" required max={today()} value={date} error={fieldError(error, "Movement.Date")} onChange={(event) => setDate(event.target.value)} />
        <Field label={text.days} required autoComplete="off" hint={text.daysHint} value={days} error={fieldError(error, "Movement.Days")} onChange={(event) => setDays(event.target.value)} />
        <Field label="Açıklama" required={kind === "Adjustment"} maxLength={500} autoComplete="off" hint={text.noteHint} value={note} error={fieldError(error, "Movement.Note")} onChange={(event) => setNote(event.target.value)} />
      </div>
      <FormError error={error} shown={["Movement.Date", "Movement.Days", "Movement.Note"]} />
      {error && isOutcomeUnknown(error) && <p className="ez-hint">Yeniden Kaydet'e basabilirsiniz; ikinci bir satır yazılmaz.</p>}
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="secondary" onClick={onLeave}>Vazgeç</Button>
      </div>
    </form>
  );
}
