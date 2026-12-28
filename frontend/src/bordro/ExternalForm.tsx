import { useState } from "react";
import type { PayrollPersonDetail, StatementLine } from "../api/payroll";
import { useFocusedForm } from "../izin/useFocusedForm";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { toMoneyInput } from "../ui/money";
import { readAmounts } from "./amounts";
import { lineNames, lines } from "./labels";

type Amounts = PayrollPersonDetail["external"]["amounts"];
type Props = { amounts: Amounts; save: (amounts: { line: StatementLine; amount: string }[]) => Promise<void>; onLeave: () => void };

const toTexts = (amounts: Amounts) =>
  Object.fromEntries(lineNames.map((line) => [line, toMoneyInput(amounts.find((written) => written.line === line)?.amount ?? null)])) as Record<StatementLine, string>;

/** Müşavirin programındaki bordronun elle yazılması. */
export function ExternalForm({ amounts, save, onLeave }: Props) {
  const [texts, setTexts] = useState(() => toTexts(amounts));
  const { busy, error, submit } = useSubmit(() => {
    const read = readAmounts(texts);
    return save(lineNames.flatMap((line) => (read[line] === null ? [] : [{ line, amount: read[line] }])));
  });
  const form = useFocusedForm(error);
  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <p className="ez-hint">Müşavirin programındaki bordroda gördüğünüz tutarları yazın. Boş bıraktığınız kalem karşılaştırılmaz; tutarı sıfırsa 0 yazın.</p>
      <div className="ez-grid">
        {lineNames.map((line) => (
          <Field key={line} label={`${lines[line]} (TL)`} inputMode="decimal" autoComplete="off" value={texts[line]} error={fieldError(error, line)} onChange={(event) => setTexts({ ...texts, [line]: event.target.value })} />
        ))}
      </div>
      <FormError error={error} shown={lineNames} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="secondary" onClick={onLeave}>{error?.status === 409 ? "Güncel tutarlara dön" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}
