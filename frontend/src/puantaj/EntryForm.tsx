import { useEffect, useRef, useState } from "react";
import { ApiError, isOutcomeUnknown } from "../api/client";
import { addEntry, addSickReport, useMissingReasons, type EntryDetails, type Month, type TimesheetEntry } from "../api/timesheets";
import { Button } from "../ui/Button";
import { Field, SelectField } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { SICK_REPORT, emptyValues, formKinds, isRange, isWork, toEntry, toValues, type FormKind, type Values } from "./entryValues";
import { lastDay } from "./month";

type Props = {
  owner: { companyId: number; employeeId: number };
  month: Month;
  requestId: string;
  replaced?: TimesheetEntry;
  onSaved: () => Promise<void>;
  /** Vazgeçince ya da kayıt başkasınca değiştirilmişse güncel aya döner. */
  onLeave: () => void;
};

/** Raporun hataları izin formunun adlarıyla gelir. */
const errorOf = (error: ApiError | undefined, field: string) => fieldError(error, `Entry.${field}`) ?? fieldError(error, `Leave.${field}`);
const shownFields = ["Kind", "StartDate", "EndDate", "Minutes", "MealDays", "Reason", "Note"].flatMap((field) => [`Entry.${field}`, `Leave.${field}`]);

/** Yeni istisna ve düzeltme. Kuralları sunucu denetler; hatalar kutuların altında görünür. */
export function EntryForm({ owner, month, requestId, replaced, onSaved, onLeave }: Props) {
  const [values, setValues] = useState<Values>(() => (replaced ? toValues(replaced.entry) : emptyValues));
  const form = useRef<HTMLFormElement>(null);
  const { busy, error, submit } = useSubmit(async () => {
    const entry = toEntry(values, month);
    await (values.kind === SICK_REPORT
      ? addSickReport(owner, requestId, entry.startDate, entry.endDate)
      : addEntry(owner, requestId, entry as EntryDetails, replaced));
    await onSaved();
  });

  // Form, basılan düğmenin yerini alır; klavye ve ekran okuyucu sayfanın başına düşmemeli.
  useEffect(() => form.current?.querySelector<HTMLElement>("select, input")?.focus(), []);
  useEffect(() => {
    if (error) form.current?.querySelector<HTMLElement>("[aria-invalid]")?.focus();
  }, [error]);

  const bind = (name: keyof Values, field: string) => ({
    value: values[name],
    error: errorOf(error, field),
    autoComplete: "off",
    onChange: (event: { target: { value: string } }) => setValues({ ...values, [name]: event.target.value }),
  });

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <div className="ez-grid">
        <SelectField label="Ne yazılacak?" required disabled={replaced !== undefined} {...bind("kind", "Kind")}>
          {Object.entries(formKinds).filter(([kind]) => !replaced || kind !== SICK_REPORT).map(([kind, text]) => <option key={kind} value={kind}>{text}</option>)}
        </SelectField>
        <KindFields kind={values.kind} companyId={owner.companyId} month={month} bind={bind} />
      </div>
      <SaveError error={error} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="secondary" onClick={onLeave}>{error?.status === 409 ? "Güncel aya dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}

type Bind = (name: keyof Values, field: string) => { value: string; error: string | undefined; autoComplete: string; onChange: (event: { target: { value: string } }) => void };

function KindFields({ kind, companyId, month, bind }: { kind: FormKind; companyId: number; month: Month; bind: Bind }) {
  const reasons = useMissingReasons(companyId).data ?? [];
  const dates = { type: "date", min: `${month}-01`, max: lastDay(month) };

  if (kind === "MealDays") return <Field label="Yemek verilen gün" inputMode="numeric" required hint="Yazılmazsa çalışılan gün sayılır." {...bind("mealDays", "MealDays")} />;
  return (
    <>
      {kind === "Absence" && (
        <SelectField label="Neden" required hint="İzin ve rapor bu listede yoktur; onlar kendi kayıtlarından gelir." {...bind("reason", "Reason")}>
          <option value="">Seçilmedi</option>
          {reasons.map(({ code, name }) => <option key={code} value={code}>{name}</option>)}
        </SelectField>
      )}
      {isRange(kind) ? (
        <>
          <Field label="İlk gün" type="date" required {...bind("startDate", "StartDate")} />
          <Field label="Son gün" type="date" required hint="Aradaki hafta tatilleri de sayılır." {...bind("endDate", "EndDate")} />
        </>
      ) : <Field label="Gün" required {...dates} {...bind("startDate", "StartDate")} />}
      {isWork(kind) && <Field label="Süre (saat)" inputMode="decimal" required hint="1,5 gibi. Yarım saatten azı yarım saat, fazlası bir saat yazılır." {...bind("hours", "Minutes")} />}
      {kind !== SICK_REPORT && <Field label="Not" maxLength={500} {...bind("note", "Note")} />}
    </>
  );
}

function SaveError({ error }: { error: ApiError | undefined }) {
  if (error && isOutcomeUnknown(error)) {
    return (
      <p className="ez-form-error" role="alert">
        {error.message} Kaydın yazılıp yazılmadığı belli değil. Bilgileri değiştirmeden yeniden Kaydet'e basın; ikinci bir kayıt oluşmaz.
      </p>
    );
  }
  return <FormError error={error} shown={shownFields} />;
}
