import { downloadDocument, type DocumentType, type EmployeeDocument, type Folder } from "../api/documents";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { daysBetween, formatDate, formatDay, today } from "../ui/dates";
import { More } from "../ui/Disclosure";
import { FormError, useSubmit } from "../ui/form";
import { Icon } from "../ui/Icon";
import { openFile } from "../ui/openFile";
import { saveFile } from "../ui/saveFile";
import type { DocumentState } from "./arrange";
import { iconOf } from "./icons";

type MissingProps = { type: DocumentType; locked: boolean; onUpload: () => void };

/** Dosyada bulunması gereken ama olmayan belgenin boş çerçevesi. */
export const MissingTile = ({ type: { code, name }, locked, onUpload }: MissingProps) => (
  <li className="ez-doc ez-doc--gap">
    <div className="ez-doc__face"><Icon name={iconOf(code)} size={34} /></div>
    <div className="ez-doc__text"><h3>{name}</h3><p className="ez-meta">Eksik</p></div>
    <div className="ez-doc__foot"><Button variant="quiet" icon="upload" aria-label={`Yükle: ${name}`} disabled={locked} onClick={onUpload}>Yükle</Button></div>
  </li>
);

type Props = {
  folder: Folder;
  document: EmployeeDocument;
  typeName: string;
  state: DocumentState;
  /** Bölümde bir kayıt sürüyor; yeni form açılmaz. */
  locked: boolean;
  onEdit: () => void;
  onWithdraw: () => void;
};

/** Bir belge: türü, son tarihi ve üzerinde yapılabilenler. */
export function DocumentTile({ folder, document, typeName, state, locked, onEdit, onWithdraw }: Props) {
  const { id, fileName, unreadable } = document;
  const load = () => downloadDocument(folder, id);
  const open = useSubmit(() => openFile(load, fileName));
  const save = useSubmit(async () => saveFile(await load(), fileName));
  const busy = open.busy || save.busy;

  return (
    <li className={unreadable || state !== "fine" ? "ez-doc" : "ez-doc ez-doc--ok"}>
      <div className="ez-doc__face">
        <StateBadge document={document} state={state} />
        <span className="ez-doc__paper"><Icon name={iconOf(document.document.type)} size={30} /></span>
      </div>
      <Caption document={document} typeName={typeName} />
      <div className="ez-doc__foot" role="group" aria-label={`${typeName}: ${fileName || "okunamıyor"}`}>
        {!unreadable && <Button variant="quiet" icon="eye" disabled={busy} onClick={() => void open.submit()}>{open.busy ? "Açılıyor…" : "Aç"}</Button>}
        <More label={typeName}>
          {!unreadable && (
            <>
              <Button variant="quiet" icon="download" disabled={busy} onClick={() => void save.submit()}>{save.busy ? "İniyor…" : "İndir"}</Button>
              <Button variant="quiet" icon="edit" disabled={locked} onClick={onEdit}>Düzelt</Button>
            </>
          )}
          <Button variant="quiet" icon="undo" disabled={locked} onClick={onWithdraw}>Geri çek</Button>
          <p className="ez-meta">{summaryOf(document)}</p>
        </More>
      </div>
      <FormError error={open.error ?? save.error} />
    </li>
  );
}

function StateBadge({ document: { unreadable, document: { expiresOn } }, state }: { document: EmployeeDocument; state: DocumentState }) {
  if (unreadable) return <Badge tone="warning">Okunamıyor</Badge>;
  if (state === "fine") return null;
  if (state === "expired") return <Badge tone="danger">Dolmuş</Badge>;
  const days = daysBetween(today(), expiresOn!);
  return <Badge tone="warning" icon="clock">{days === 0 ? "Bugün" : `${days} gün`}</Badge>;
}

function Caption({ document: { unreadable, uploadedAtUtc, document: { expiresOn, description } }, typeName }: { document: EmployeeDocument; typeName: string }) {
  return (
    <div className="ez-doc__text">
      <h3>{typeName}</h3>
      <p className="ez-meta">{expiresOn ? describeExpiry(expiresOn) : `${formatDay(uploadedAtUtc)} tarihinde eklendi`}</p>
      {description && <p className="ez-meta">{description}</p>}
      {unreadable && <p>Dosyası açılamıyor. Geri çekmeden önce sistem yöneticisine haber verin.</p>}
    </div>
  );
}

const describeExpiry = (date: string) => `${date < today() ? "Süresi doldu" : "Son tarih"}: ${formatDate(date)}`;

const megabytes = new Intl.NumberFormat("tr-TR", { maximumFractionDigits: 1 });

const formatSize = (bytes: number) =>
  bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${megabytes.format(bytes / 1024 / 1024)} MB`;

export const summaryOf = ({ fileName, sizeBytes, uploadedAtUtc }: EmployeeDocument) =>
  [fileName, formatSize(sizeBytes), `${formatDay(uploadedAtUtc)} tarihinde yüklendi`].filter(Boolean).join(" · ");
