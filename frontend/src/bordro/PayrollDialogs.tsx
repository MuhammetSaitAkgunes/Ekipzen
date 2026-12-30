import { useRef, useState } from "react";
import type { PayrollMonth } from "../api/payroll";
import type { Month } from "../api/timesheets";
import { formatMonth } from "../puantaj/month";
import { Button } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { DialogList } from "../ui/DialogList";
import { FormError, useSubmit } from "../ui/form";
import { ReasonDialog } from "../ui/ReasonDialog";

type ApproveProps = { month: Month; payroll: PayrollMonth; approve: (acceptsOpenItems: boolean) => Promise<void>; onLeave: () => void };

export function ApproveDialog({ month, payroll: { hasOpenItems, people }, approve, onLeave }: ApproveProps) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [accepts, setAccepts] = useState(false);
  const { busy, error, submit } = useSubmit(async () => {
    await approve(accepts);
    dialog.current?.close();
  });
  const calculated = people.filter(({ grossPay }) => grossPay !== null).length;
  return (
    <Dialog ref={dialog} icon="check" title={`${formatMonth(month)} bordrosu onaylansın mı?`} onClose={onLeave}>
      <DialogList
        items={[
          { icon: "lock", text: "Bordro bu haliyle dondurulur." },
          { icon: "team", text: `Hesaplanan ${calculated} kişi yalnız kendi bordrosunu görebilir. Onaydan önce hiçbir personel bordrosunu göremez.` },
          { icon: "undo", text: "Gerekirse gerekçe yazıp onayı geri alırsınız." },
        ]}
      />
      {hasOpenItems && (
        <label className="ez-check">
          <input type="checkbox" checked={accepts} onChange={(event) => setAccepts(event.target.checked)} />
          Hesaplanamayan, karşılaştırılmamış, farklı çıkan ya da önceki ayların eski haline dayanan kişileri gördüm.
        </label>
      )}
      <FormError error={error} />
      <div className="ez-actions">
        <Button size="lg" icon="check" disabled={busy || (hasOpenItems && !accepts)} onClick={() => void submit()}>{busy ? "Onaylanıyor…" : "Onaylıyorum"}</Button>
        <Button size="lg" variant="quiet" onClick={() => dialog.current?.close()}>Vazgeç</Button>
      </div>
    </Dialog>
  );
}

type WithdrawProps = { month: Month; withdraw: (reason: string) => Promise<void>; onLeave: () => void };

export const WithdrawDialog = ({ month, withdraw, onLeave }: WithdrawProps) => (
  <ReasonDialog
    icon="undo"
    title={`${formatMonth(month)} onayı geri alınsın mı?`}
    items={[
      { icon: "alert", text: "Personel bu ayın bordrosunu göremez olur." },
      { icon: "clock", text: "Onayın kaydı ve gerekçeniz silinmez." },
    ]}
    label="Neden geri alınıyor?"
    button="Geri al"
    busyButton="Geri alınıyor…"
    action={withdraw}
    onLeave={onLeave}
  />
);
