import { Button } from "./Button";
import { FormError, useSubmit } from "./form";

type Props = {
  /** Neyin sorulduğu; ekran okuyucu düğmelerden önce okur. */
  label: string;
  question: string;
  /** Adımı yapan düğmenin yazısı. */
  button: string;
  action: () => Promise<void>;
  onCancel: () => void;
};

/** Geri dönüşü olmayan adım, satırın altında ikinci bir basış ister. */
export function Confirm({ label, question, button, action, onCancel }: Props) {
  const { busy, error, submit } = useSubmit(action);
  return (
    <div className="ez-panel" role="group" aria-label={label}>
      <p>{question}</p>
      <FormError error={error} />
      <div className="ez-actions">
        <Button disabled={busy} onClick={() => void submit()}>{busy ? "Kaydediliyor…" : button}</Button>
        <Button variant="quiet" onClick={onCancel}>Vazgeç</Button>
      </div>
    </div>
  );
}
