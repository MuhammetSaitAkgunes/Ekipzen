import type { ReactNode } from "react";
import { downloadDocument, type EmployeeDocument, type Folder } from "../api/documents";
import { Badge } from "../ui/Badge";
import { formatDate, formatDay, today } from "../ui/dates";
import { FormError, useSubmit } from "../ui/form";
import { openFile } from "../ui/openFile";
import { saveFile } from "../ui/saveFile";

type Props = {
  folder: Folder;
  document: EmployeeDocument;
  typeName: string;
  /** Bölümde bir kayıt sürüyor; yeni form açılmaz. */
  locked: boolean;
  onEdit: () => void;
  onWithdraw: () => void;
  /** Satırın altında açılan form. */
  children?: ReactNode;
};

/** Bir belge ve üzerinde yapılabilenler. */
export function DocumentRow({ folder, document, typeName, locked, onEdit, onWithdraw, children }: Props) {
  const { id, fileName, unreadable } = document;
  const load = () => downloadDocument(folder, id);
  const open = useSubmit(() => openFile(load, fileName));
  const save = useSubmit(async () => saveFile(await load(), fileName));
  const busy = open.busy || save.busy;

  return (
    <li className="ez-doc">
      <Caption document={document} typeName={typeName} />
      <div className="ez-doc__actions" role="group" aria-label={`${typeName}: ${fileName || "okunamıyor"}`}>
        {!unreadable && (
          <>
            <button type="button" className="ez-link" disabled={busy} onClick={() => void open.submit()}>{open.busy ? "Açılıyor…" : "Aç"}</button>
            <button type="button" className="ez-link" disabled={busy} onClick={() => void save.submit()}>{save.busy ? "İniyor…" : "İndir"}</button>
            <button type="button" className="ez-link" disabled={locked} onClick={onEdit}>Düzelt</button>
          </>
        )}
        <button type="button" className="ez-link" disabled={locked} onClick={onWithdraw}>Geri çek</button>
      </div>
      <FormError error={open.error ?? save.error} />
      {children}
    </li>
  );
}

function Caption({ document, typeName }: { document: EmployeeDocument; typeName: string }) {
  const { unreadable, document: { expiresOn, description } } = document;
  return (
    <div className="ez-doc__main">
      <p className="ez-doc__title">{typeName} {unreadable && <Badge tone="warning">Okunamıyor</Badge>} {expiresOn && <Expiry date={expiresOn} />}</p>
      {description && <p>{description}</p>}
      {unreadable && <p>Bu belgenin adı ve dosyası açılamıyor. Önce sistem yöneticisine haber verin; geri çekerseniz yeniden açılamaz.</p>}
      <p className="ez-hint">{summaryOf(document)}</p>
    </div>
  );
}

const Expiry = ({ date }: { date: string }) =>
  date < today() ? <Badge tone="warning">Süresi doldu: {formatDate(date)}</Badge> : <Badge>Son tarih: {formatDate(date)}</Badge>;

const megabytes = new Intl.NumberFormat("tr-TR", { maximumFractionDigits: 1 });

const formatSize = (bytes: number) =>
  bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${megabytes.format(bytes / 1024 / 1024)} MB`;

export const summaryOf = ({ fileName, sizeBytes, uploadedAtUtc }: EmployeeDocument) =>
  [fileName, formatSize(sizeBytes), `${formatDay(uploadedAtUtc)} tarihinde yüklendi`].filter(Boolean).join(" · ");
