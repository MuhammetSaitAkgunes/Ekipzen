import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { reloadPay } from "../api/pay";
import { downloadExternalTemplate, importExternal, type ExternalImportReport, type RowMessage } from "../api/payroll";
import type { Month } from "../api/timesheets";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, useSubmit } from "../ui/form";
import { saveFile } from "../ui/saveFile";
import { Section } from "../ui/Section";

type Props = { companyId: number; month: Month };

/** Müşavirin programındaki tutarların Excel'le gelmesi. Hangi program olduğu önemli değildir; tek kişi elle de yazılabilir. */
export function ExternalFileSection({ companyId, month }: Props) {
  const queryClient = useQueryClient();
  const [file, setFile] = useState<File>();
  const [report, setReport] = useState<ExternalImportReport>();
  const template = useSubmit(async () => saveFile(await downloadExternalTemplate(companyId, month), `bordro-karsilastirma-${month}.xlsx`));
  const upload = useSubmit(async () => {
    setReport(undefined);
    setReport(await importExternal(companyId, month, file!));
    await reloadPay(queryClient, companyId);
  });

  return (
    <Section
      title="Müşavirin programıyla karşılaştır"
      actions={<Button variant="secondary" disabled={template.busy} onClick={() => void template.submit()}>{template.busy ? "Hazırlanıyor…" : "Şablonu indir"}</Button>}
    >
      <p className="ez-hint">Şablonda ayın kişileri hazırdır; bildiğiniz sütunları doldurun, boş bıraktığınız kalem karşılaştırılmaz. Sütun başlıkları tanınan başka bir Excel dosyası da yüklenebilir. Tek kişiyi elle yazmak için adına basın.</p>
      <FormError error={template.error} />
      {report && <Report report={report} />}
      <form className="ez-form" onSubmit={upload.submit}>
        <Field label="Doldurulmuş Excel dosyası" type="file" accept=".xlsx,.xls" hint="Dosya saklanmaz. Dosyadaki kişilerin önceki tutarları yenileriyle değişir." onChange={(event) => { upload.clearError(); setFile(event.target.files?.[0]); }} />
        <FormError error={upload.error} />
        <div className="ez-actions"><Button type="submit" disabled={upload.busy || !file}>{upload.busy ? "Okunuyor…" : "Yükle ve karşılaştır"}</Button></div>
      </form>
    </Section>
  );
}

const Report = ({ report: { saved, problems, warnings } }: { report: ExternalImportReport }) => (
  <>
    <p className="ez-notice" role="status">{saved} kişinin tutarları yazıldı.</p>
    <Rows title="Yazılmayan satırlar" text={`${problems.length} satır yazılmadı:`} rows={problems} />
    <Rows title="Denetlenecek satırlar" text={`${warnings.length} satır yazıldı ama denetlenmeli:`} rows={warnings} />
  </>
);

const Rows = ({ title, text, rows }: { title: string; text: string; rows: RowMessage[] }) => rows.length > 0 && (
  <section className="ez-form-warning" aria-label={title}>
    <p>{text}</p>
    <ul>{rows.map(({ row, message }) => <li key={row}>{row}. satır: {message}</li>)}</ul>
  </section>
);
