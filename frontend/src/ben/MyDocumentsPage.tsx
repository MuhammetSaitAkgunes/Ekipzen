import { useQueryClient } from "@tanstack/react-query";
import { useState, type ReactNode } from "react";
import {
  downloadMyFiledDocument, downloadMySubmission, reloadMyDocuments, takeBackDocument, useMyDocuments, useMyDocumentTypes, type MyDocuments, type MyDocumentType, type MySubmission,
} from "../api/me";
import type { SubmissionStatus } from "../api/submissions";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDate, formatDay } from "../ui/dates";
import { FormError, useSubmit } from "../ui/form";
import { Loaded } from "../ui/Loaded";
import { openFile } from "../ui/openFile";
import { Section } from "../ui/Section";
import { useMyCompanyId } from "./MyFrame";
import { SendForm } from "./SendForm";

const statuses: Record<SubmissionStatus, { text: string; tone: "success" | "warning" | "neutral" }> = {
  Pending: { text: "Firma bakacak", tone: "warning" },
  Accepted: { text: "Kabul edildi", tone: "success" },
  Rejected: { text: "Kabul edilmedi", tone: "neutral" },
  TakenBack: { text: "Geri alındı", tone: "neutral" },
};

/** Çalışanın gönderdiği belgeler ve dosyasında ona açık olanlar. */
export function MyDocumentsPage() {
  const companyId = useMyCompanyId();
  const queryClient = useQueryClient();
  const types = useMyDocumentTypes(companyId);
  const documents = useMyDocuments(companyId);
  const [sending, setSending] = useState(false);
  const [sent, setSent] = useState(false);

  if (sending && types.data) {
    return (
      <Section title="Belge gönder">
        <SendForm companyId={companyId} types={types.data.filter(({ canSend }) => canSend)} onClose={() => setSending(false)} onSent={async () => {
          await reloadMyDocuments(queryClient, companyId);
          setSending(false);
          setSent(true);
        }} />
      </Section>
    );
  }

  const open = () => {
    setSent(false);
    setSending(true);
  };
  return (
    <>
      <h1>Belgelerim</h1>
      {sent && <p className="ez-notice" role="status">Belgeniz firmaya iletildi. Sonucunu burada görürsünüz.</p>}
      <Loaded query={types}>
        {(known) => (
          <>
            <Button size="lg" block onClick={open}>Belge gönder</Button>
            <Loaded query={documents}>{(data) => <Lists companyId={companyId} documents={data} types={known} />}</Loaded>
          </>
        )}
      </Loaded>
    </>
  );
}

function Lists({ companyId, documents: { submissions, onFile }, types }: { companyId: number; documents: MyDocuments; types: MyDocumentType[] }) {
  const nameOf = (code: string | null) => types.find((type) => type.code === code)?.name ?? "Belge";
  if (submissions.length + onFile.length === 0) return <p className="ez-hint">Henüz belgeniz yok.</p>;
  return (
    <>
      {submissions.length > 0 && (
        <Section title="Gönderdikleriniz">
          <ul className="ez-docs">
            {submissions.map((item) => <SentDocument key={item.id} companyId={companyId} item={item} typeName={nameOf(item.type)} />)}
          </ul>
        </Section>
      )}
      {onFile.length > 0 && (
        <Section title="Firmadaki dosyanızdan">
          <ul className="ez-docs">
            {onFile.map(({ id, type, expiresOn, filedAtUtc }) => (
              <DocumentLine key={id} title={nameOf(type)} open={() => openFile(() => downloadMyFiledDocument(companyId, id), nameOf(type))}>
                <p className="ez-hint">{formatDay(filedAtUtc)} tarihinde eklendi{expiresOn && `, son tarihi ${formatDate(expiresOn)}`}</p>
              </DocumentLine>
            ))}
          </ul>
        </Section>
      )}
    </>
  );
}

function SentDocument({ companyId, item, typeName }: { companyId: number; item: MySubmission; typeName: string }) {
  const { id, fileName, sentAtUtc, status, message } = item;
  const queryClient = useQueryClient();
  const reload = () => reloadMyDocuments(queryClient, companyId);
  const takeBack = useSubmit(async () => {
    try {
      await takeBackDocument(companyId, id);
    } finally {
      // Hatada da okunur: firma arada karar vermiş olabilir.
      await reload();
    }
  });
  return (
    <DocumentLine
      title={typeName}
      badge={<Badge tone={statuses[status].tone}>{statuses[status].text}</Badge>}
      open={() => openFile(() => downloadMySubmission(companyId, id), fileName)}
      actions={status === "Pending" && <button type="button" className="ez-link" disabled={takeBack.busy} onClick={() => void takeBack.submit()}>Geri al</button>}
    >
      {message && <p>Firmanın açıklaması: {message}</p>}
      <p className="ez-hint">{fileName}, {formatDay(sentAtUtc)} tarihinde gönderildi</p>
      <FormError error={takeBack.error} />
    </DocumentLine>
  );
}

type LineProps = { title: string; badge?: ReactNode; open: () => Promise<void>; actions?: ReactNode; children: ReactNode };

function DocumentLine({ title, badge, open, actions, children }: LineProps) {
  const opening = useSubmit(open);
  return (
    <li className="ez-doc">
      <div className="ez-doc__main">
        <p className="ez-doc__title">{title} {badge}</p>
        {children}
        <FormError error={opening.error} />
      </div>
      <div className="ez-doc__actions" role="group" aria-label={title}>
        <button type="button" className="ez-link" disabled={opening.busy} onClick={() => void opening.submit()}>{opening.busy ? "Açılıyor…" : "Aç"}</button>
        {actions}
      </div>
    </li>
  );
}
