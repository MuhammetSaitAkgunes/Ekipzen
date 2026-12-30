import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link } from "react-router";
import { useDocumentCategories, type DocumentCategory } from "../api/documents";
import {
  acceptSubmission, downloadSubmission, rejectSubmission, reloadSubmissions, usePendingSubmissions, type PendingSubmission,
} from "../api/submissions";
import { DetailFields, detailErrors, findType } from "../belgeler/DetailFields";
import { iconOf } from "../belgeler/icons";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { useFocusedForm } from "../izin/useFocusedForm";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDay } from "../ui/dates";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { Chip, Hero } from "../ui/Hero";
import { Item } from "../ui/Item";
import { Loaded } from "../ui/Loaded";
import { openFile } from "../ui/openFile";
import { Section } from "../ui/Section";

/** Çalışanların gönderdiği, karar bekleyen belgeler. Kabul edilen belge personelin dosyasına geçer. */
export function SubmissionsPage() {
  const { id: companyId } = useOpenCompany();
  const submissions = usePendingSubmissions(companyId);
  const categories = useDocumentCategories(companyId);
  return (
    <>
      <Hero
        title="Gelen belgeler"
        chips={submissions.data && (submissions.data.length > 0 ? <Chip icon="inbox">{submissions.data.length} belge karar bekliyor</Chip> : <Chip icon="check">Bekleyen yok</Chip>)}
        help={<p>Çalışanların kendi girişinden gönderdikleri. Kabul edene kadar özlük dosyasında sayılmazlar.</p>}
      />
      <Section title="Karar bekleyenler" flush>
        <Loaded query={categories}>
          {(types) => (
            <Loaded query={submissions}>
              {(items) => (items.length === 0
                ? <p className="ez-section__body" role="status">Bekleyen belge yok.</p>
                : (
                  <ul className="ez-items">
                    {items.map((item) => <Row key={item.submission.id} companyId={companyId} item={item} categories={types} />)}
                  </ul>
                ))}
            </Loaded>
          )}
        </Loaded>
      </Section>
    </>
  );
}

type RowProps = { companyId: number; item: PendingSubmission; categories: DocumentCategory[] };
type Decision = "accept" | "reject";

function Row({ companyId, item, categories }: RowProps) {
  const { firstName, lastName, submission: { document, fileName, unreadable } } = item;
  const [decision, setDecision] = useState<Decision>();
  const open = useSubmit(() => openFile(() => downloadSubmission(companyId, item), fileName));
  const typeName = findType(categories, document.type)?.name ?? "Belge";
  const Form = decision === "accept" ? AcceptForm : RejectForm;
  const name = `${firstName} ${lastName}`;
  return (
    <Item
      icon={iconOf(document.type)}
      title={typeName}
      badges={unreadable && <Badge tone="warning">Okunamıyor</Badge>}
      details={<Sender companyId={companyId} item={item} />}
      label={`${name}: ${typeName}`}
      actions={!decision && (
        <>
          {!unreadable && (
            <>
              <Button variant="quiet" icon="eye" disabled={open.busy} onClick={() => void open.submit()}>{open.busy ? "Açılıyor…" : "Aç"}</Button>
              <Button variant="soft" icon="check" onClick={() => setDecision("accept")}>Kabul et</Button>
            </>
          )}
          <Button variant="quiet" onClick={() => setDecision("reject")}>Kabul etme</Button>
        </>
      )}
    >
      <FormError error={open.error} />
      {decision && <Form companyId={companyId} item={item} categories={categories} onClose={() => setDecision(undefined)} />}
    </Item>
  );
}

const Sender = ({ companyId, item: { employeeId, firstName, lastName, submission: { document, fileName, sentAtUtc, unreadable } } }: Omit<RowProps, "categories">) => (
  <>
    <p><Link className="ez-link" to={paths.employee(companyId, employeeId)}>{firstName} {lastName}</Link></p>
    {document.description && <p>{document.description}</p>}
    <p className="ez-meta">{unreadable ? "Bu belgenin adı ve dosyası açılamıyor. Sistem yöneticisine haber verin." : `${fileName}, ${formatDay(sentAtUtc)} tarihinde gönderildi`}</p>
  </>
);

type FormProps = RowProps & { onClose: () => void };

/** Kararı yazar ve listeyi tazeler. Belgeye arada karar verilmişse kişi bunu yazıyla görür, kapatınca satır düşer. */
function useDecision({ companyId, item, onClose }: FormProps, decide: () => Promise<unknown>) {
  const queryClient = useQueryClient();
  const reload = () => reloadSubmissions(queryClient, companyId, item.employeeId);
  const form = useSubmit(async () => {
    await decide();
    await reload();
  });
  const close = () => {
    if (form.error) void reload();
    onClose();
  };
  return { ...form, close };
}

function AcceptForm(props: FormProps) {
  const { companyId, item, categories } = props;
  const [details, setDetails] = useState(item.submission.document);
  const { busy, error, submit, close } = useDecision(props, () => acceptSubmission(companyId, item, details));
  const form = useFocusedForm(error);
  return (
    <form ref={form} className="ez-panel" aria-label="Belgeyi kabul et" onSubmit={submit}>
      <p className="ez-meta">Belge personelin dosyasına bu bilgilerle eklenir. Tür ya da tarih yanlışsa burada düzeltin.</p>
      <div className="ez-grid">
        <DetailFields categories={categories} details={details} error={error} onChange={setDetails} />
      </div>
      <FormError error={error} shown={detailErrors} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Ekleniyor…" : "Dosyasına ekle"}</Button>
        <Button variant="quiet" disabled={busy} onClick={close}>Vazgeç</Button>
      </div>
    </form>
  );
}

function RejectForm(props: FormProps) {
  const { companyId, item } = props;
  const [message, setMessage] = useState("");
  const { busy, error, submit, close } = useDecision(props, () => rejectSubmission(companyId, item, message));
  const form = useFocusedForm(error);
  return (
    <form ref={form} className="ez-panel" aria-label="Belgeyi kabul etme" onSubmit={submit}>
      <Field label="Çalışana açıklama" required maxLength={200} autoComplete="off" hint="Kişi bunu okur. Ne yapması gerektiğini yazın: “Fotoğraf okunmuyor, yeniden çekin.”" value={message} error={fieldError(error, "Message")} onChange={(event) => setMessage(event.target.value)} />
      <FormError error={error} shown={["Message"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Gönderiliyor…" : "Kabul etme"}</Button>
        <Button variant="quiet" disabled={busy} onClick={close}>Vazgeç</Button>
      </div>
    </form>
  );
}
