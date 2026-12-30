import { useRef } from "react";
import type { ClosingItem } from "../api/closings";
import type { Month } from "../api/timesheets";
import { formatMonth } from "../puantaj/month";
import { Button } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { DialogList } from "../ui/DialogList";
import { FormError, useSubmit } from "../ui/form";
import { ReasonDialog } from "../ui/ReasonDialog";
import { nameOf } from "./labels";

const MOST_NAMES = 3;

/** `2 uyarı duruyor: Hakan Yurtseven, Elif Sönmez.` */
const describeWarnings = (warnings: ClosingItem[]) => {
  const names = [...new Set(warnings.flatMap(({ person }) => (person ? nameOf(person) : [])))];
  const rest = names.length - MOST_NAMES;
  return `${warnings.length} uyarı duruyor: ${names.slice(0, MOST_NAMES).join(", ")}${rest > 0 ? ` ve ${rest} kişi daha` : ""}.`;
};

type CloseProps = { month: Month; people: number; warnings: ClosingItem[]; close: () => Promise<void>; onLeave: () => void };

export function CloseDialog({ month, people, warnings, close, onLeave }: CloseProps) {
  const dialog = useRef<HTMLDialogElement>(null);
  const { busy, error, submit } = useSubmit(async () => {
    await close();
    dialog.current?.close();
  });
  return (
    <Dialog ref={dialog} icon="lock" title={`${formatMonth(month)} kapatılsın mı?`} onClose={onLeave}>
      <DialogList
        items={[
          { icon: "team", text: `${people} kişinin sayıları donar.` },
          { icon: "lock", text: "Bu aya puantaj, izin, ücret ve kural yazılamaz." },
          { icon: "undo", text: "Gerekirse gerekçe yazıp geri açarsınız." },
          ...(warnings.length > 0 ? [{ icon: "warning" as const, text: describeWarnings(warnings), isWarning: true }] : []),
        ]}
      />
      <FormError error={error} />
      <div className="ez-actions">
        <Button size="lg" icon="lock" disabled={busy} onClick={() => void submit()}>{busy ? "Kapatılıyor…" : "Onaylıyorum, kapat"}</Button>
        <Button size="lg" variant="quiet" onClick={() => dialog.current?.close()}>Vazgeç</Button>
      </div>
    </Dialog>
  );
}

type ReopenProps = { month: Month; reopen: (reason: string) => Promise<void>; onLeave: () => void };

export const ReopenDialog = ({ month, reopen, onLeave }: ReopenProps) => (
  <ReasonDialog
    icon="undo"
    title={`${formatMonth(month)} geri açılsın mı?`}
    items={[
      { icon: "alert", text: "Firmanın onayı düşer, ay yeniden onaylanıp kapatılmalı." },
      { icon: "clock", text: "Kapanışın kaydı ve gerekçeniz geçmişte kalır." },
    ]}
    label="Neden geri açılıyor?"
    button="Geri aç"
    busyButton="Açılıyor…"
    action={reopen}
    onLeave={onLeave}
  />
);
