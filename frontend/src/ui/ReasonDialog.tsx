import { useRef, useState, type ComponentProps } from "react";
import { Button } from "./Button";
import { Dialog } from "./Dialog";
import { DialogList } from "./DialogList";
import { Field } from "./Field";
import { FormError, fieldError, useSubmit } from "./form";
import type { IconName } from "./Icon";

type Props = {
  icon: IconName;
  title: string;
  /** Adımın neye yol açacağı. */
  items: ComponentProps<typeof DialogList>["items"];
  /** Gerekçe kutusunun adı. */
  label: string;
  button: string;
  busyButton: string;
  action: (reason: string) => Promise<void>;
  onLeave: () => void;
};

/** Verilmiş bir onayı gerekçesiyle geri alan pencere. */
export function ReasonDialog({ icon, title, items, label, button, busyButton, action, onLeave }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [reason, setReason] = useState("");
  const { busy, error, submit } = useSubmit(async () => {
    await action(reason);
    dialog.current?.close();
  });
  return (
    <Dialog ref={dialog} icon={icon} title={title} onClose={onLeave}>
      <DialogList items={items} />
      <form className="ez-form" onSubmit={submit}>
        <Field label={label} autoComplete="off" value={reason} error={fieldError(error, "Reason")} onChange={(event) => setReason(event.target.value)} />
        <FormError error={error} shown={["Reason"]} />
        <div className="ez-actions">
          <Button type="submit" size="lg" icon={icon} disabled={busy}>{busy ? busyButton : button}</Button>
          <Button size="lg" variant="quiet" onClick={() => dialog.current?.close()}>Vazgeç</Button>
        </div>
      </form>
    </Dialog>
  );
}
