import { deleteWage, saveWage, useWages, type Wage } from "../api/pay";
import type { LeaveOwner } from "../api/leaves";
import { Button } from "../ui/Button";
import { Loaded } from "../ui/Loaded";
import { formatMoney } from "../ui/money";
import { Section } from "../ui/Section";
import { bases } from "./labels";
import { TermList } from "./TermList";
import { useTermEditor } from "./useTermEditor";
import { WageForm } from "./WageForm";

/**
 * Personelin aylık ücretleri. Zam yeni bir aydır; eskisi geçmiş aylar için kalır.
 * @param periodStart Süren çalışma döneminin ilk ayı; kişi yeniden işe alınmadıysa boş.
 */
export function WagesSection({ owner, periodStart }: { owner: LeaveOwner; periodStart: string }) {
  const wages = useWages(owner);
  const editor = useTermEditor<Wage>(owner.companyId);

  if (editor.isOpen) {
    const { initial } = editor;
    return (
      <Section title={initial ? "Ücreti düzelt" : "Ücret ekle"}>
        <WageForm
          initial={initial}
          previous={wages.data?.[0]}
          periodStart={periodStart}
          save={async (effectiveFrom, amount, basis) => {
            await saveWage(owner, effectiveFrom, initial?.version ?? null, amount, basis);
            await editor.close("Ücret kaydedildi.");
          }}
          onLeave={() => void editor.close()}
        />
      </Section>
    );
  }

  return (
    <Section title="Ücret" actions={wages.data && <Button variant="secondary" onClick={() => editor.open("new")}>Ücret ekle</Button>}>
      {editor.message && <p className="ez-notice" role="status">{editor.message}</p>}
      <Loaded query={wages}>
        {(list) => (list.length === 0
          ? <p className="ez-hint">Henüz ücret girilmedi. Puantajdaki ek kazançların tutarı ücret girilince hesaplanır.</p>
          : (
            <TermList
              terms={list}
              question="Bu ücret silinsin mi? Geçerli olduğu aylar bir önceki ücrete döner."
              describe={({ amount, basis }) => (amount === null ? "Kayıt okunamıyor. Düzelt'e basıp yeniden yazın." : `Aylık ${formatMoney(amount)}, ${bases[basis].toLocaleLowerCase("tr-TR")}`)}
              onEdit={editor.open}
              remove={async (wage) => {
                await deleteWage(owner, wage);
                await editor.close("Ücret silindi.");
              }}
            />
          ))}
      </Loaded>
    </Section>
  );
}
