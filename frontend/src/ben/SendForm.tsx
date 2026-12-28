import { useState, type ChangeEvent } from "react";
import { ApiError, isOutcomeUnknown } from "../api/client";
import { MAX_FILE_BYTES, type DocumentDetails } from "../api/documents";
import { sendMyDocument, type MyDocumentType } from "../api/me";
import { DetailFields, detailErrors } from "../belgeler/DetailFields";
import { Button } from "../ui/Button";
import { FormError, useSubmit } from "../ui/form";
import { preparePhoto } from "../ui/photo";

type Props = { companyId: number; types: MyDocumentType[]; onSent: () => Promise<void>; onClose: () => void };

const fileProblem = (message: string) => new ApiError(400, message);

/** Türü seçilir, fotoğraf çekilir ya da dosya seçilir, gönderilir. */
export function SendForm({ companyId, types, onSent, onClose }: Props) {
  // Formla birlikte doğar; bağlantı koptuğunda yinelenen gönderim aynı numarayı taşır.
  const [requestId] = useState(() => crypto.randomUUID());
  const [details, setDetails] = useState<DocumentDetails>({ type: "", expiresOn: null, description: null });
  const [file, setFile] = useState<File>();
  const [preparing, setPreparing] = useState(false);

  // Fotoğraf gönderirken değil seçilince hazırlanır: yinelenen gönderim bayt bayt aynı dosyayı taşımalı.
  const choose = async ({ target }: ChangeEvent<HTMLInputElement>) => {
    const chosen = target.files?.[0];
    if (!chosen) return;
    // Hazırlanırken önceki dosya durursa kişi yenisini seçtiğini sanıp eskisini gönderirdi.
    setFile(undefined);
    setPreparing(true);
    setFile(await preparePhoto(chosen));
    setPreparing(false);
  };
  const { busy, error, submit } = useSubmit(async () => {
    if (!file) throw fileProblem("Fotoğraf çekin ya da dosya seçin.");
    if (file.size > MAX_FILE_BYTES) throw fileProblem("Dosya en fazla 10 MB olabilir.");
    await sendMyDocument(companyId, { requestId, details, file });
    await onSent();
  });

  return (
    <form className="ez-form" aria-label="Belge gönder" onSubmit={submit}>
      <DetailFields categories={[{ code: "sendable", name: "Gönderebileceğiniz belgeler", types }]} details={details} error={error} onChange={setDetails} />
      <div className="ez-pick">
        <FilePick label="Fotoğraf çek" accept="image/*" capture="environment" disabled={preparing} onChange={choose} />
        {/* Türler tek tek yazılır: iPhone kendi biçimindeki fotoğrafı ancak o zaman JPEG'e çevirir. */}
        <FilePick label="Dosya seç" accept="image/jpeg,image/png,application/pdf" disabled={preparing} onChange={choose} />
      </div>
      <p className="ez-hint" role="status">{pickHint(preparing, file)}</p>
      <FormError error={error} shown={detailErrors} />
      {error && isOutcomeUnknown(error) && <p className="ez-hint">Yeniden Gönder'e basabilirsiniz; ikinci bir belge oluşmaz.</p>}
      <Button type="submit" size="lg" block disabled={busy || preparing}>{busy ? "Gönderiliyor…" : "Gönder"}</Button>
      <Button variant="secondary" block disabled={busy} onClick={onClose}>Vazgeç</Button>
    </form>
  );
}

const pickHint = (preparing: boolean, file?: File) => {
  if (preparing) return "Fotoğraf hazırlanıyor…";
  return file ? `Seçilen: ${file.name}` : "Fotoğraf ya da PDF, en çok 10 MB.";
};

type PickProps = { label: string; accept: string; capture?: "environment"; disabled: boolean; onChange: (event: ChangeEvent<HTMLInputElement>) => Promise<void> };

/** Tarayıcının küçük dosya düğmesi yerine parmakla basılacak genişlikte bir düğme. */
const FilePick = ({ label, onChange, ...input }: PickProps) => (
  <label className="ez-btn ez-btn--secondary ez-btn--lg">
    {label}
    <input type="file" className="ez-sr" {...input} onChange={(event) => void onChange(event)} />
  </label>
);
