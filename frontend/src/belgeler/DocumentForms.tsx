import { useState } from "react";
import { updateDocument, withdrawDocument, type DocumentCategory, type EmployeeDocument, type Folder } from "../api/documents";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError } from "../ui/form";
import { DetailFields, detailErrors } from "./DetailFields";
import { useDocumentSubmit } from "./useDocumentSubmit";

type Props = { folder: Folder; document: EmployeeDocument; onSaved: () => void; onClose: () => void };

const MAX_REASON = 200;

export function EditForm({ folder, document, categories, onSaved, onClose }: Props & { categories: DocumentCategory[] }) {
  // Açılırken okunan sürüm tutulur: arkada tazelenen liste, başkasının değişikliğini görmeden ezdirirdi.
  const [opened] = useState(document);
  const [details, setDetails] = useState(opened.document);
  const { busy, error, submit } = useDocumentSubmit(folder, async () => {
    await updateDocument(folder, opened, details);
    onSaved();
  });

  return (
    <form className="ez-panel" aria-label={`${opened.fileName}: düzelt`} onSubmit={submit}>
      <div className="ez-grid">
        <DetailFields categories={categories} details={details} error={error} onChange={setDetails} />
      </div>
      <p className="ez-hint">Dosyanın kendisi yanlışsa belgeyi geri çekip doğrusunu yükleyin.</p>
      <FormError error={error} shown={detailErrors} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Vazgeç</Button>
      </div>
    </form>
  );
}

export function WithdrawForm({ folder, document, onSaved, onClose }: Props) {
  const [reason, setReason] = useState("");
  const { busy, error, submit } = useDocumentSubmit(folder, async () => {
    await withdrawDocument(folder, document.id, reason);
    onSaved();
  });

  return (
    <form className="ez-panel" aria-label={`${document.fileName}: geri çek`} onSubmit={submit}>
      <p className="ez-hint">Belge listeden düşer ve bir daha açılamaz. Kaydı ve nedeni aşağıdaki “Geri çekilenler” içinde kalır.</p>
      <Field label="Neden" required maxLength={MAX_REASON} autoComplete="off" value={reason} error={fieldError(error, "Reason")} onChange={(event) => setReason(event.target.value)} />
      <FormError error={error} shown={["Reason"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Geri çekiliyor…" : "Geri çek"}</Button>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Vazgeç</Button>
      </div>
    </form>
  );
}
