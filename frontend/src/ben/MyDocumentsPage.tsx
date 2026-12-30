import { useQueryClient } from "@tanstack/react-query";
import { useState, type ReactNode } from "react";
import {
  downloadMyFiledDocument, downloadMySubmission, reloadMyDocuments, takeBackDocument, useMyDocuments, useMyDocumentTypes, type MyDocuments, type MyDocumentType, type MySubmission,
} from "../api/me";
import type { SubmissionStatus } from "../api/submissions";
import { iconOf } from "../belgeler/icons";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDate, formatDay } from "../ui/dates";
import { Folder } from "../ui/Drawings";
import { Empty } from "../ui/Empty";
import { FormError, useSubmit } from "../ui/form";
import type { IconName } from "../ui/Icon";
import { Item } from "../ui/Item";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { openFile } from "../ui/openFile";
import { Section } from "../ui/Section";
import { useMyCompanyId } from "./MyFrame";
import { MyPage } from "./MyPage";
import { SendForm } from "./SendForm";

const statuses: Record<SubmissionStatus, { text: string; tone: "success" | "warning" | "neutral"; icon?: IconName }> = {
  Pending: { text: "Firma bakacak", tone: "warning", icon: "clock" },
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
      <MyPage title="Belge gönder" isForm>
        <SendForm companyId={companyId} types={types.data.filter(({ canSend }) => canSend)} onClose={() => setSending(false)} onSent={async () => {
          await reloadMyDocuments(queryClient, companyId);
          setSending(false);
          setSent(true);
        }} />
      </MyPage>
    );
  }

  const open = () => {
    setSent(false);
    setSending(true);
  };
  return (
    <MyPage title="Belgelerim">
      <Loaded query={types}>
        {(known) => (
          <>
            <Button size="lg" block icon="camera" onClick={open}>Belge gönder</Button>
            {sent && <Notice role="status"><p>Belgeniz firmaya iletildi. Sonucunu burada görürsünüz.</p></Notice>}
            <Loaded query={documents}>{(data) => <Lists companyId={companyId} documents={data} types={known} />}</Loaded>
          </>
        )}
      </Loaded>
    </MyPage>
  );
}

function Lists({ companyId, documents: { submissions, onFile }, types }: { companyId: number; documents: MyDocuments; types: MyDocumentType[] }) {
  const nameOf = (code: string | null) => types.find((type) => type.code === code)?.name ?? "Belge";
  if (submissions.length + onFile.length === 0) return <Empty title="Henüz belge yok" drawing={<Folder />} />;
  return (
    <>
      {submissions.length > 0 && (
        <Section title="Gönderdikleriniz" flush>
          <ul className="ez-items">
            {submissions.map((item) => <SentDocument key={item.id} companyId={companyId} item={item} typeName={nameOf(item.type)} />)}
          </ul>
        </Section>
      )}
      {onFile.length > 0 && (
        <Section title="Firmadaki dosyanızdan" flush>
          <ul className="ez-items">
            {onFile.map(({ id, type, expiresOn, filedAtUtc }) => (
              <DocumentLine key={id} icon={iconOf(type)} title={nameOf(type)} open={() => openFile(() => downloadMyFiledDocument(companyId, id), nameOf(type))}>
                <p className="ez-meta">{formatDay(filedAtUtc)} tarihinde eklendi{expiresOn && `, son tarihi ${formatDate(expiresOn)}`}</p>
              </DocumentLine>
            ))}
          </ul>
        </Section>
      )}
    </>
  );
}

function SentDocument({ companyId, item, typeName }: { companyId: number; item: MySubmission; typeName: string }) {
  const { id, type, fileName, sentAtUtc, status, message } = item;
  const { text, tone, icon } = statuses[status];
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
      icon={iconOf(type)}
      title={typeName}
      badge={<Badge tone={tone} icon={icon}>{text}</Badge>}
      open={() => openFile(() => downloadMySubmission(companyId, id), fileName)}
      actions={status === "Pending" && <Button variant="quiet" icon="undo" disabled={takeBack.busy} onClick={() => void takeBack.submit()}>Geri al</Button>}
    >
      <p className="ez-meta">{fileName}, {formatDay(sentAtUtc)}</p>
      {message && <p className="ez-quote"><span className="ez-sr">Firmanın açıklaması: </span>{message}</p>}
      <FormError error={takeBack.error} />
    </DocumentLine>
  );
}

type LineProps = { icon: IconName; title: string; badge?: ReactNode; open: () => Promise<void>; actions?: ReactNode; children: ReactNode };

function DocumentLine({ icon, title, badge, open, actions, children }: LineProps) {
  const opening = useSubmit(open);
  return (
    <Item
      icon={icon}
      title={title}
      badges={badge}
      label={title}
      actions={
        <>
          <Button variant="quiet" icon="eye" disabled={opening.busy} onClick={() => void opening.submit()}>{opening.busy ? "Açılıyor…" : "Aç"}</Button>
          {actions}
        </>
      }
      details={children}
    >
      <FormError error={opening.error} />
    </Item>
  );
}
