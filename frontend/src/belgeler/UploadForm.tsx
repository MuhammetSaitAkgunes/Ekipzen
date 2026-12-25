import { useState } from "react";
import { ApiError, isOutcomeUnknown } from "../api/client";
import { ACCEPTED_FILES, MAX_FILE_BYTES, uploadDocument, type DocumentCategory, type Folder } from "../api/documents";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { DetailFields, detailErrors } from "./DetailFields";
import type { Save } from "./save";

type Props = { folder: Folder; categories: DocumentCategory[]; save: Save; onSaved: () => void; onClose: () => void };

const fileProblem = (message: string) => new ApiError(400, message, { errors: { File: [message] } });

export function UploadForm({ folder, categories, save, onSaved, onClose }: Props) {
  // Formla birlikte doğar; bağlantı koptuğunda yinelenen yükleme aynı numarayı taşır.
  const [requestId] = useState(() => crypto.randomUUID());
  const [details, setDetails] = useState({ type: "", expiresOn: null as string | null, description: null as string | null });
  const [file, setFile] = useState<File>();

  const { busy, error, submit } = useSubmit(async () => {
    if (!file) throw fileProblem("Dosyayı seçin.");
    if (file.size > MAX_FILE_BYTES) throw fileProblem("Dosya en fazla 10 MB olabilir.");
    await save(() => uploadDocument(folder, { requestId, details, file }));
    onSaved();
  });

  return (
    <form className="ez-panel" aria-label="Belge yükle" onSubmit={submit}>
      <div className="ez-grid">
        <Field label="Dosya" type="file" accept={ACCEPTED_FILES} hint="PDF, JPG, PNG ya da Word (.docx), en çok 10 MB." error={fieldError(error, "File")} onChange={(event) => setFile(event.target.files?.[0])} />
        <DetailFields categories={categories} details={details} error={error} onChange={setDetails} />
      </div>
      <UploadError error={error} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Yükleniyor…" : "Yükle"}</Button>
        <Button variant="secondary" disabled={busy} onClick={onClose}>Kapat</Button>
      </div>
    </form>
  );
}

function UploadError({ error }: { error: ApiError | undefined }) {
  if (error && isOutcomeUnknown(error)) {
    return (
      <p className="ez-form-error" role="alert">
        {error.message} Belgenin kaydedilip kaydedilmediği belli değil. Bilgileri değiştirmeden yeniden Yükle'ye basın; ikinci bir belge oluşmaz.
      </p>
    );
  }
  return <FormError error={error} shown={["File", ...detailErrors]} />;
}
