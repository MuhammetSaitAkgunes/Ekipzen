import { useState } from "react";
import { ApiError } from "../api/client";
import type { DayKind, WorkDay, WorkPattern, Weekday } from "../api/leaves";
import { Button } from "../ui/Button";
import { today } from "../ui/dates";
import { Field, SelectField } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { dayKinds, parseHours, toHours, weekdays } from "./fields";
import { useFocusedForm } from "./useFocusedForm";

type Row = { day: Weekday; kind: DayKind; hours: string };

type Props = {
  /** Düzeltilen düzen; yoksa yeni düzen açılır. */
  initial?: WorkPattern;
  save: (effectiveFrom: string, days: WorkDay[]) => Promise<void>;
  onLeave: () => void;
};

/** Yaygın düzen önerilir, kişi değiştirir: hafta içi dokuz saat, cumartesi çalışılmaz, pazar hafta tatili. */
const usualKinds: Partial<Record<Weekday, DayKind>> = { Saturday: "Off", Sunday: "WeeklyRest" };
const usualWeek = (Object.keys(weekdays) as Weekday[]).map((day): Row => ({ day, kind: usualKinds[day] ?? "Work", hours: "9:00" }));

const toRows = (pattern: WorkPattern) =>
  pattern.days.map(({ day, kind, minutes }): Row => ({ day, kind, hours: kind === "Work" ? toHours(minutes) : "9:00" }));

/** @throws {ApiError} Süre okunamıyorsa; kutusunun altında görünür. */
const toDays = (rows: Row[]) => {
  const unreadable = rows.filter(({ kind, hours }) => kind === "Work" && parseHours(hours) === null);
  if (unreadable.length > 0) {
    throw new ApiError(400, "Süre okunamadı.", { errors: Object.fromEntries(unreadable.map(({ day }) => [day, ["Süreyi 9 ya da 7:30 gibi yazın."]])) });
  }
  return rows.map(({ day, kind, hours }): WorkDay => ({ day, kind, minutes: kind === "Work" ? parseHours(hours)! : 0 }));
};

export function WorkPatternForm({ initial, save, onLeave }: Props) {
  const [rows, setRows] = useState(() => (initial ? toRows(initial) : usualWeek));
  const [effectiveFrom, setEffectiveFrom] = useState(initial?.effectiveFrom ?? `${today().slice(0, 4)}-01-01`);
  const { busy, error, submit } = useSubmit(async () => {
    if (!effectiveFrom) throw new ApiError(400, "Tarih yazılmalı.", { errors: { EffectiveFrom: ["Geçerli olduğu ilk gün yazılmalı."] } });
    await save(effectiveFrom, toDays(rows));
  });
  const form = useFocusedForm(error);
  const change = (day: Weekday, next: Partial<Row>) => setRows((current) => current.map((row) => (row.day === day ? { ...row, ...next } : row)));

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <p className="ez-hint">
        Hafta tatili olan günler yıllık izinden düşmez. Çalışılmayan ama hafta tatili de olmayan gün düşer; sözleşmede cumartesi hafta tatili yazıyorsa Hafta tatili seçin.
      </p>
      <Field label="Geçerli olduğu ilk gün" type="date" required readOnly={initial !== undefined} hint={initial ? "Tarih yanlışsa bu düzeni silip yenisini ekleyin." : "Bu günden önceki izinler sayılamaz."} value={effectiveFrom} error={fieldError(error, "EffectiveFrom")} onChange={(event) => setEffectiveFrom(event.target.value)} />
      <div className="ez-grid">
        {rows.map(({ day, kind, hours }) => (
          <div key={day} className="ez-form">
            <SelectField label={weekdays[day]} value={kind} onChange={(event) => change(day, { kind: event.target.value as DayKind })}>
              {Object.entries(dayKinds).map(([key, text]) => <option key={key} value={key}>{text}</option>)}
            </SelectField>
            {kind === "Work" && (
              <Field label={`${weekdays[day]} çalışma süresi (saat)`} inputMode="text" autoComplete="off" hint="Molalar hariç, 9 ya da 7:30 gibi." value={hours} error={fieldError(error, day)} onChange={(event) => change(day, { hours: event.target.value })} />
            )}
          </div>
        ))}
      </div>
      <FormError error={error} shown={["EffectiveFrom", ...Object.keys(weekdays)]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="secondary" onClick={onLeave}>{error?.status === 409 ? "Güncel düzene dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}
