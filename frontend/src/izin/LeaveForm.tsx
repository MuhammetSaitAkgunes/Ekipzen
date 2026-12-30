import { useState } from "react";
import { isOutcomeUnknown } from "../api/client";
import type { LeaveDetails, LeaveType } from "../api/leaves";
import { Button } from "../ui/Button";
import { Field, SelectField } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { useFocusedForm } from "./useFocusedForm";

type Name = keyof LeaveDetails;
type Props = {
  types: LeaveType[];
  save: (leave: Record<Name, string | null>) => Promise<void>;
  onLeave: () => void;
  button?: string;
  /** Telefonda düğmeler parmakla basılacak genişliktedir. */
  screen?: keyof typeof looks;
};

const looks = {
  phone: { box: "ez-form", submit: { size: "lg", block: true }, cancel: { block: true } },
  desk: { box: "ez-actions", submit: {}, cancel: {} },
} as const;
const names: Name[] = ["type", "startDate", "endDate", "note"];
const serverField = (name: Name) => `Leave.${name[0]!.toUpperCase()}${name.slice(1)}`;

/** Yeni izin talebi. Kuralları sunucu denetler; kaydedince onay bekler. */
export function LeaveForm({ types, save, onLeave, button = "Kaydet", screen = "desk" }: Props) {
  const [values, setValues] = useState<Record<Name, string>>({ type: types.find(({ isAnnual }) => isAnnual)?.code ?? "", startDate: "", endDate: "", note: "" });
  const { busy, error, submit } = useSubmit(() =>
    save({ type: values.type, startDate: values.startDate || null, endDate: values.endDate || null, note: values.note.trim() || null }));
  const form = useFocusedForm(error);
  const look = looks[screen];
  const bind = (name: Name) => ({
    value: values[name],
    error: fieldError(error, serverField(name)),
    onChange: ({ target }: { target: { value: string } }) => setValues((current) => ({ ...current, [name]: target.value })),
  });

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <div className="ez-grid">
        <SelectField label="İzin türü" required {...bind("type")}>
          {types.map(({ code, name }) => <option key={code} value={code}>{name}</option>)}
        </SelectField>
        <Field label="İlk gün" type="date" required {...bind("startDate")} />
        <Field label="Son gün" type="date" required min={values.startDate || undefined} hint="İşe dönmeden önceki gün." {...bind("endDate")} />
        <Field label="Not" maxLength={500} autoComplete="off" optional {...bind("note")} />
      </div>
      <FormError error={error} shown={names.map(serverField)} />
      {error && isOutcomeUnknown(error) && <p className="ez-meta">Düğmeye yeniden basabilirsiniz; ikinci bir talep açılmaz.</p>}
      <div className={look.box}>
        <Button type="submit" {...look.submit} disabled={busy}>{busy ? "Gönderiliyor…" : button}</Button>
        <Button variant="quiet" {...look.cancel} onClick={onLeave}>Vazgeç</Button>
      </div>
    </form>
  );
}
