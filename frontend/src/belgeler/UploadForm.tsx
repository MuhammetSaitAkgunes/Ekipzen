import { useState } from "react";
import { ApiError, isOutcomeUnknown } from "../api/client";
import { ACCEPTED_FILES, MAX_FILE_BYTES, uploadDocument, type DocumentCategory, type DocumentDetails, type Folder } from "../api/documents";
import { Button } from "../ui/Button";
import { FileField } from "../ui/Field";
import { useFocusedForm } from "../izin/useFocusedForm";
import { Notice } from "../ui/Notice";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { DetailFields, detailErrors } from "./DetailFields";
import type { Save } from "./save";

/** @property type Seçili gelen tür. */
type Props = { folder: Folder; categories: DocumentCategory[]; type?: string; save: Save; onSaved: () => void; onClose: () => void };

const fileProblem = (message: string) => new ApiError(400, message, { errors: { File: [message] } });

export function UploadForm({ folder, categories, type = "", save, onSaved, onClose }: Props) {
  // Formla birlikte doğar; bağlantı koptuğunda yinelenen yükleme aynı numarayı taşır.
  const [requestId] = useState(() => crypto.randomUUID());
  const [details, setDetails] = useState<DocumentDetails>({ type, expiresOn: null, description: null });
  const [file, setFile] = useState<File>();

  const { busy, error, submit } = useSubmit(async () => {
    if (!file) throw fileProblem("Dosyayı seçin.");
    if (file.size > MAX_FILE_BYTES) throw fileProblem("Dosya en fazla 10 MB olabilir.");
    await save(() => uploadDocument(folder, { requestId, details, file }));
    onSaved();
  });

  const form = useFocusedForm(error);

  return (
    <form ref={form} className="ez-upload" aria-label="Belge yükle" onSubmit={submit}>
      <FileField label="Dosya" chosen={file?.name} accept={ACCEPTED_FILES} hint="PDF, JPG, PNG ya da Word (.docx), en çok 10 MB." error={fieldError(error, "File")} onChange={(event) => setFile(event.target.files?.[0])} />
      <div className="ez-form">
        <DetailFields categories={categories} details={details} error={error} onChange={setDetails} />
        <UploadError error={error} />
        <div className="ez-actions">
          <Button type="submit" icon="upload" disabled={busy}>{busy ? "Yükleniyor…" : "Yükle"}</Button>
          <Button variant="quiet" disabled={busy} onClick={onClose}>Kapat</Button>
        </div>
      </div>
    </form>
  );
}

function UploadError({ error }: { error: ApiError | undefined }) {
  if (error && isOutcomeUnknown(error)) {
    return (
      <Notice tone="danger" role="alert">
        <p>{error.message} Belgenin kaydedilip kaydedilmediği belli değil. Bilgileri değiştirmeden yeniden Yükle'ye basın; ikinci bir belge oluşmaz.</p>
      </Notice>
    );
  }
  return <FormError error={error} shown={["File", ...detailErrors]} />;
}
