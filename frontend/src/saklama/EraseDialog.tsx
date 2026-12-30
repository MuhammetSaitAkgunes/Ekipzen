import { useEffect, useRef, useState, type RefObject } from "react";
import { Button } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { DialogList } from "../ui/DialogList";
import { FormError, useSubmit } from "../ui/form";
import { Notice } from "../ui/Notice";

/** Silmenin sonucu. @property waiting Dosyası diskten henüz kaldırılamayanlar. */
export type EraseOutcome = { isErased: true; waiting: number } | { isErased: false; reason: string };

/** @property types Silinecek belgelerin türleri, seçilen sırayla. */
type Props = { name: string; types: string[]; erase: () => Promise<EraseOutcome>; onLeave: () => void };

/**
 * Geri dönüşü olmayan adım: düğme, kişi bunu ayrıca işaretleyene kadar kapalıdır. Sonuç da burada yazar; sayfanın başında yazsaydı
 * listenin altındaki kişi onu görmezdi.
 */
export function EraseDialog({ name, types, erase, onLeave }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [outcome, setOutcome] = useState<EraseOutcome>();
  const close = () => dialog.current?.close();
  // Pencere zararsız düğmede açılır; boşluk tuşu onayı işaretlemesin.
  useEffect(() => focusSafe(dialog), []);
  return (
    <Dialog ref={dialog} icon="alert" title={titleOf(types.length, outcome)} onClose={onLeave}>
      {outcome
        ? <Outcome dialog={dialog} name={name} count={types.length} outcome={outcome} onClose={close} />
        : <Question name={name} types={types} erase={async () => setOutcome(await erase())} onCancel={close} />}
    </Dialog>
  );
}

type DialogRef = RefObject<HTMLDialogElement | null>;

const focusSafe = (dialog: DialogRef) => dialog.current?.querySelector<HTMLElement>("[data-safe]")?.focus();

const titleOf = (count: number, outcome: EraseOutcome | undefined) => {
  if (!outcome) return `${count} belge kalıcı silinsin mi?`;
  return outcome.isErased ? "Silindi" : "Hiçbir belge silinmedi";
};

type QuestionProps = { name: string; types: string[]; erase: () => Promise<void>; onCancel: () => void };

function Question({ name, types, erase, onCancel }: QuestionProps) {
  const [isSure, setIsSure] = useState(false);
  const { busy, error, submit } = useSubmit(erase);
  return (
    <>
      <Notice tone="danger">
        <p><strong>Ekipzen'den geri getirilemez.</strong></p>
        <p>Dosya, adı ve açıklaması silinir.</p>
      </Notice>
      <DialogList
        items={[
          { icon: "person", text: `${name}: ${types.join(", ")}.` },
          { icon: "gavel", text: "Süren bir dava ya da denetim varsa silmeyin." },
          { icon: "clock", text: "Hangi türden belgeyi kimin ne zaman sildiği kayıtta kalır." },
        ]}
      />
      <label className="ez-check">
        <input type="checkbox" checked={isSure} onChange={(event) => setIsSure(event.target.checked)} />
        Geri getirilemeyeceğini biliyorum
      </label>
      <FormError error={error} />
      <div className="ez-actions">
        <Button size="lg" variant="secondary" data-safe onClick={onCancel}>Vazgeç</Button>
        <button type="button" className="ez-btn ez-btn--danger ez-btn--lg" disabled={busy || !isSure} onClick={() => void submit()}>
          {busy ? "Siliniyor…" : `${types.length} belgeyi kalıcı sil`}
        </button>
      </div>
    </>
  );
}

type OutcomeProps = { dialog: DialogRef; name: string; count: number; outcome: EraseOutcome; onClose: () => void };

function Outcome({ dialog, name, count, outcome, onClose }: OutcomeProps) {
  // Silme düğmesi kaybolunca odak da kaybolmasın.
  useEffect(() => focusSafe(dialog), [dialog]);
  return (
    <>
      {outcome.isErased
        ? (
          <Notice role="status">
            <p>{name}: {count} belge kalıcı silindi.</p>
            {outcome.waiting > 0 && <p>{outcome.waiting} dosya diskten henüz kaldırılamadı. Silinenler bölümünden yeniden deneyin.</p>}
          </Notice>
        )
        : <Notice tone="warning" role="alert"><p>{outcome.reason}</p></Notice>}
      <div className="ez-actions"><Button size="lg" data-safe onClick={onClose}>Listeye dön</Button></div>
    </>
  );
}
