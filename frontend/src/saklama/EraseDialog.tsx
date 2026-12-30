import { useRef, useState } from "react";
import { Button } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { DialogList } from "../ui/DialogList";
import { FormError, useSubmit } from "../ui/form";

/** @property types Silinecek belgelerin türleri, seçilen sırayla. */
type Props = { name: string; types: string[]; erase: () => Promise<void>; onLeave: () => void };

/** Geri dönüşü olmayan adım. Düğme, kişi bunu ayrıca işaretleyene kadar kapalıdır. */
export function EraseDialog({ name, types, erase, onLeave }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [isSure, setIsSure] = useState(false);
  const { busy, error, submit } = useSubmit(async () => {
    await erase();
    dialog.current?.close();
  });
  return (
    <Dialog ref={dialog} icon="alert" title={`${types.length} belge kalıcı silinsin mi?`} onClose={onLeave}>
      <DialogList
        items={[
          { icon: "person", text: `${name}: ${types.join(", ")}.` },
          { icon: "warning", text: "Dosya, adı ve açıklaması silinir. Ekipzen'den geri getirilemez.", isWarning: true },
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
        <Button size="lg" disabled={busy || !isSure} onClick={() => void submit()}>{busy ? "Siliniyor…" : "Kalıcı sil"}</Button>
        <Button size="lg" variant="quiet" onClick={() => dialog.current?.close()}>Vazgeç</Button>
      </div>
    </Dialog>
  );
}
