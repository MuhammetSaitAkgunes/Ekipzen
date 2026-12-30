import { useRef, useState } from "react";
import { Button } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { DialogList } from "../ui/DialogList";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";

type Props = { years: number; save: (years: number) => Promise<void>; onLeave: () => void };

/** Sınırlar sunucudakiyle aynıdır (`RetentionSetting`). */
const [MIN, MAX] = [1, 40];

export function PeriodDialog({ years, save, onLeave }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [text, setText] = useState(String(years));
  const { busy, error, submit } = useSubmit(async () => {
    await save(Number(text));
    dialog.current?.close();
  });
  return (
    <Dialog ref={dialog} icon="tune" title="Saklama süresi" onClose={onLeave}>
      <DialogList
        items={[
          { icon: "personOut", text: "Süre, kişinin son çalışma gününden sayılır." },
          { icon: "archive", text: "Kısaltınca liste uzar, siz onaylamadan hiçbir belge silinmez." },
        ]}
      />
      <form className="ez-form" onSubmit={submit}>
        <Field
          label="Kaç yıl saklansın?" type="number" inputMode="numeric" required min={MIN} max={MAX} step={1}
          value={text} error={fieldError(error, "Years")} onChange={(event) => setText(event.target.value)}
        />
        <FormError error={error} shown={["Years"]} />
        <div className="ez-actions">
          <Button type="submit" size="lg" disabled={busy || text === String(years)}>{busy ? "Kaydediliyor…" : "Süreyi kaydet"}</Button>
          <Button size="lg" variant="quiet" onClick={() => dialog.current?.close()}>Vazgeç</Button>
        </div>
      </form>
    </Dialog>
  );
}
