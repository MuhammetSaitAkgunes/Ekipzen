import { useState } from "react";
import { updateDocument, withdrawDocument, type DocumentCategory, type EmployeeDocument, type Folder } from "../api/documents";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { useFocusedForm } from "../izin/useFocusedForm";
import { DetailFields, detailErrors } from "./DetailFields";
import type { Save } from "./save";

type Props = { folder: Folder; document: EmployeeDocument; save: Save; onSaved: () => void; onClose: () => void };

const MAX_REASON = 200;

export function EditForm({ folder, document, categories, save, onSaved, onClose }: Props & { categories: DocumentCategory[] }) {
  // Açılırken okunan sürüm tutulur: arkada tazelenen liste, başkasının değişikliğini görmeden ezdirirdi.
  const [opened] = useState(document);
  const [details, setDetails] = useState(opened.document);
  const { busy, error, submit } = useSubmit(async () => {
    await save(() => updateDocument(folder, opened, details));
    onSaved();
  });

  const form = useFocusedForm(error);

  return (
    <form ref={form} className="ez-panel" aria-label={`${opened.fileName}: düzelt`} onSubmit={submit}>
      <div className="ez-grid">
        <DetailFields categories={categories} details={details} error={error} onChange={setDetails} />
      </div>
      <p className="ez-meta">Dosyanın kendisi yanlışsa belgeyi geri çekip doğrusunu yükleyin.</p>
      <FormError error={error} shown={detailErrors} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="quiet" disabled={busy} onClick={onClose}>Vazgeç</Button>
      </div>
    </form>
  );
}

export function WithdrawForm({ folder, document, save, onSaved, onClose }: Props) {
  const [reason, setReason] = useState("");
  const { busy, error, submit } = useSubmit(async () => {
    await save(() => withdrawDocument(folder, document.id, reason));
    onSaved();
  });

  const form = useFocusedForm(error);

  return (
    <form ref={form} className="ez-panel" aria-label={`${document.fileName || "Okunamayan belge"}: geri çek`} onSubmit={submit}>
      <p className="ez-meta">Belge listeden düşer ve bir daha açılamaz. Kaydı ve nedeni “Geri çekilenler” içinde kalır.</p>
      <Field label="Neden" required maxLength={MAX_REASON} autoComplete="off" value={reason} error={fieldError(error, "Reason")} onChange={(event) => setReason(event.target.value)} />
      <FormError error={error} shown={["Reason"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Geri çekiliyor…" : "Geri çek"}</Button>
        <Button variant="quiet" disabled={busy} onClick={onClose}>Vazgeç</Button>
      </div>
    </form>
  );
}
