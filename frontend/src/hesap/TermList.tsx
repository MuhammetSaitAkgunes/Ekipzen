import { useState } from "react";
import type { PayTerm } from "../api/pay";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { Confirm } from "../ui/Confirm";
import { Item } from "../ui/Item";
import { formatStart, startsMidMonth } from "./starts";

/** @property describe Kaydın bir satırlık içeriği. @property question Silmeden önce sorulan soru. */
type Props<T> = { terms: T[]; question: string; describe: (term: T) => string; onEdit: (term: T) => void; remove: (term: T) => Promise<void> };

/** Bir günden başlayarak geçerli kayıtlar, en yenisi önce; ücret ve hesap kuralı aynı biçimde durur. */
export const TermList = <T extends PayTerm>({ terms, question, describe, onEdit, remove }: Props<T>) => (
  <ul className="ez-items ez-items--inset">
    {terms.map((term) => (
      <Term key={term.effectiveFrom} term={term} question={question} onEdit={() => onEdit(term)} remove={() => remove(term)} text={describe(term)} />
    ))}
  </ul>
);

type TermProps = { term: PayTerm; question: string; onEdit: () => void; remove: () => Promise<void>; text: string };

function Term({ term: { effectiveFrom, isCurrent }, question, onEdit, remove, text }: TermProps) {
  const [asking, setAsking] = useState(false);
  const start = formatStart(effectiveFrom);
  return (
    <Item
      icon="calendar"
      title={`${start} ${startsMidMonth(effectiveFrom) ? "gününden" : "ayından"} itibaren`}
      badges={isCurrent && <Badge tone="success">Geçerli</Badge>}
      details={<p>{text}</p>}
      actions={(
        <>
          <Button variant="quiet" aria-label={`Düzelt: ${start}`} onClick={onEdit}>Düzelt</Button>
          <Button variant="quiet" aria-label={`Sil: ${start}`} onClick={() => setAsking(true)}>Sil</Button>
        </>
      )}
    >
      {asking && <Confirm label="Kaydı sil" question={question} button="Evet, sil" action={remove} onCancel={() => setAsking(false)} />}
    </Item>
  );
}
