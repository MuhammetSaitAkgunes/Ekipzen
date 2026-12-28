import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link } from "react-router";
import { useDocumentCategories, type DocumentCategory } from "../api/documents";
import {
  acceptSubmission, downloadSubmission, rejectSubmission, reloadSubmissions, usePendingSubmissions, type PendingSubmission,
} from "../api/submissions";
import { DetailFields, detailErrors, findType } from "../belgeler/DetailFields";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { Button } from "../ui/Button";
import { formatDay } from "../ui/dates";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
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
      <h1>Gelen belgeler</h1>
      <p className="ez-hint">Çalışanların kendi girişinden gönderdikleri. Kabul edene kadar özlük dosyasında sayılmazlar.</p>
      <Section title="Karar bekleyenler">
        <Loaded query={categories}>
          {(types) => (
            <Loaded query={submissions}>
              {(items) => (items.length === 0
                ? <p className="ez-hint" role="status">Bekleyen belge yok.</p>
                : (
                  <ul className="ez-docs">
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
  const { employeeId, firstName, lastName, submission: { document, fileName, sentAtUtc, unreadable } } = item;
  const [decision, setDecision] = useState<Decision>();
  const open = useSubmit(() => openFile(() => downloadSubmission(companyId, item), fileName));
  const typeName = findType(categories, document.type)?.name ?? "Belge";
  const Form = decision === "accept" ? AcceptForm : RejectForm;
  return (
    <li className="ez-doc">
      <div className="ez-doc__main">
        <p className="ez-doc__title"><Link to={paths.employee(companyId, employeeId)}>{firstName} {lastName}</Link> {typeName}</p>
        {document.description && <p>{document.description}</p>}
        <p className="ez-hint">{unreadable ? "Bu belgenin adı ve dosyası açılamıyor. Sistem yöneticisine haber verin." : `${fileName}, ${formatDay(sentAtUtc)} tarihinde gönderildi`}</p>
      </div>
      {!decision && (
        <div className="ez-doc__actions" role="group" aria-label={`${firstName} ${lastName}: ${typeName}`}>
          {!unreadable && (
            <>
              <button type="button" className="ez-link" disabled={open.busy} onClick={() => void open.submit()}>{open.busy ? "Açılıyor…" : "Aç"}</button>
              <button type="button" className="ez-link" onClick={() => setDecision("accept")}>Kabul et</button>
            </>
          )}
          <button type="button" className="ez-link" onClick={() => setDecision("reject")}>Kabul etme</button>
        </div>
      )}
      <FormError error={open.error} />
      {decision && <Form companyId={companyId} item={item} categories={categories} onClose={() => setDecision(undefined)} />}
    </li>
  );
}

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
  return (
    <form className="ez-panel" aria-label="Belgeyi kabul et" onSubmit={submit}>
      <p className="ez-hint">Belge personelin dosyasına bu bilgilerle eklenir. Tür ya da tarih yanlışsa burada düzeltin.</p>
      <div className="ez-grid">
        <DetailFields categories={categories} details={details} error={error} onChange={setDetails} />
      </div>
      <FormError error={error} shown={detailErrors} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Ekleniyor…" : "Dosyasına ekle"}</Button>
        <Button variant="secondary" disabled={busy} onClick={close}>Vazgeç</Button>
      </div>
    </form>
  );
}

function RejectForm(props: FormProps) {
  const { companyId, item } = props;
  const [message, setMessage] = useState("");
  const { busy, error, submit, close } = useDecision(props, () => rejectSubmission(companyId, item, message));
  return (
    <form className="ez-panel" aria-label="Belgeyi kabul etme" onSubmit={submit}>
      <Field label="Çalışana açıklama" required maxLength={200} autoComplete="off" hint="Kişi bunu okur. Ne yapması gerektiğini yazın: “Fotoğraf okunmuyor, yeniden çekin.”" value={message} error={fieldError(error, "Message")} onChange={(event) => setMessage(event.target.value)} />
      <FormError error={error} shown={["Message"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Gönderiliyor…" : "Kabul etme"}</Button>
        <Button variant="secondary" disabled={busy} onClick={close}>Vazgeç</Button>
      </div>
    </form>
  );
}
