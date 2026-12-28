import { useState } from "react";
import type { PayTerm } from "../api/pay";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { FormError, useSubmit } from "../ui/form";
import { formatStart, startsMidMonth } from "./starts";

/** @property describe Kaydın bir satırlık içeriği. @property question Silmeden önce sorulan soru. */
type Props<T> = { terms: T[]; question: string; describe: (term: T) => string; onEdit: (term: T) => void; remove: (term: T) => Promise<void> };

/** Bir günden başlayarak geçerli kayıtlar, en yenisi önce; ücret ve hesap kuralı aynı biçimde durur. */
export const TermList = <T extends PayTerm>({ terms, question, describe, onEdit, remove }: Props<T>) => (
  <ul className="ez-files">
    {terms.map((term) => (
      <Term key={term.effectiveFrom} term={term} question={question} onEdit={() => onEdit(term)} remove={() => remove(term)} text={describe(term)} />
    ))}
  </ul>
);

type TermProps = { term: PayTerm; question: string; onEdit: () => void; remove: () => Promise<void>; text: string };

function Term({ term: { effectiveFrom, isCurrent }, question, onEdit, remove, text }: TermProps) {
  const [asking, setAsking] = useState(false);
  const removal = useSubmit(remove);
  const start = formatStart(effectiveFrom);
  return (
    <li>
      <div className="ez-head">
        <h3>{start} {startsMidMonth(effectiveFrom) ? "gününden" : "ayından"} itibaren</h3>
        {isCurrent && <Badge tone="success">Geçerli</Badge>}
        <div className="ez-head__actions">
          <Button variant="secondary" aria-label={`Düzelt: ${start}`} onClick={onEdit}>Düzelt</Button>
          <Button variant="secondary" aria-label={`Sil: ${start}`} onClick={() => setAsking(true)}>Sil</Button>
        </div>
      </div>
      <p>{text}</p>
      {asking && (
        <div className="ez-panel" role="group" aria-label="Kaydı sil">
          <p>{question}</p>
          <FormError error={removal.error} />
          <div className="ez-actions">
            <Button disabled={removal.busy} onClick={() => void removal.submit()}>Evet, sil</Button>
            <Button variant="secondary" onClick={() => setAsking(false)}>Vazgeç</Button>
          </div>
        </div>
      )}
    </li>
  );
}
