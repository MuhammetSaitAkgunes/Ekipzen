import { useState, type ChangeEvent, type ReactNode } from "react";
import { ApiError, isOutcomeUnknown } from "../api/client";
import { MAX_FILE_BYTES, type DocumentDetails } from "../api/documents";
import { sendMyDocument, type MyDocumentType } from "../api/me";
import { DetailFields, detailErrors } from "../belgeler/DetailFields";
import { Button } from "../ui/Button";
import { Camera } from "../ui/Drawings";
import { FormError, useSubmit } from "../ui/form";
import { Icon } from "../ui/Icon";
import { preparePhoto } from "../ui/photo";

type Props = { companyId: number; types: MyDocumentType[]; onSent: () => Promise<void>; onClose: () => void };

const FILE_PROBLEM = "file";
const fileProblem = (message: string) => new ApiError(400, message, { code: FILE_PROBLEM });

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

  // Dosyanın hatası formun altında değil, seçildiği yerde yazar.
  const problem = error?.code === FILE_PROBLEM ? error : undefined;

  return (
    <form className="ez-form" aria-label="Belge gönder" onSubmit={submit}>
      <div className="ez-pick">
        <FilePick label="Fotoğraf çek" drawing={<Camera />} hasProblem={problem !== undefined} accept="image/*" capture="environment" disabled={preparing} onChange={choose} />
        {/* Türler tek tek yazılır: iPhone kendi biçimindeki fotoğrafı ancak o zaman JPEG'e çevirir. */}
        <FilePick label="Dosya seç" drawing={<Icon name="document" size={40} />} hasProblem={problem !== undefined} accept="image/jpeg,image/png,application/pdf" disabled={preparing} onChange={choose} />
      </div>
      <FormError error={problem} />
      <p className={file ? undefined : "ez-meta"} role="status">{pickHint(preparing, file)}</p>
      <DetailFields categories={[{ code: "sendable", name: "Gönderebileceğiniz belgeler", types }]} details={details} error={error} onChange={setDetails} />
      <FormError error={problem ? undefined : error} shown={detailErrors} />
      {error && isOutcomeUnknown(error) && <p className="ez-meta">Yeniden Gönder'e basabilirsiniz; ikinci bir belge oluşmaz.</p>}
      <Button type="submit" size="lg" block icon="upload" disabled={busy || preparing}>{busy ? "Gönderiliyor…" : "Gönder"}</Button>
      <Button variant="quiet" block disabled={busy} onClick={onClose}>Vazgeç</Button>
    </form>
  );
}

const pickHint = (preparing: boolean, file?: File) => {
  if (preparing) return "Fotoğraf hazırlanıyor…";
  return file ? `Seçilen: ${file.name}` : "Fotoğraf ya da PDF, en çok 10 MB";
};

type PickProps = { label: string; drawing: ReactNode; hasProblem: boolean; accept: string; capture?: "environment"; disabled: boolean; onChange: (event: ChangeEvent<HTMLInputElement>) => Promise<void> };

/** Tarayıcının küçük dosya düğmesi yerine parmakla basılacak genişlikte bir alan. */
const FilePick = ({ label, drawing, hasProblem, onChange, ...input }: PickProps) => (
  <label className={hasProblem ? "ez-drop ez-drop--error" : "ez-drop"}>
    {drawing}
    <span>{label}</span>
    <input type="file" {...input} onChange={(event) => void onChange(event)} />
  </label>
);
