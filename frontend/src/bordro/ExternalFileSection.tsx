import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { reloadPay } from "../api/pay";
import { downloadExternalTemplate, importExternal, type ExternalImportReport, type RowMessage } from "../api/payroll";
import type { Month } from "../api/timesheets";
import { Button } from "../ui/Button";
import { FileField } from "../ui/Field";
import { FormError, useSubmit } from "../ui/form";
import { Notice } from "../ui/Notice";
import { saveFile } from "../ui/saveFile";
import { Section } from "../ui/Section";
import { ImportedTaxBases } from "./ImportedTaxBases";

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
      help={<p>Müşavirin programından Excel'e aktarılan aylık bordro dökümünü olduğu gibi yükleyin. Başlıkları tanınmazsa şablonu indirip bildiğiniz sütunları doldurun. Dosyada olmayan kalem karşılaştırılmaz. Dosyada yıl içi vergi matrahı da varsa önceki ayların matrahı kendiliğinden dolar; elle yazdığınız değişmez. Tek kişiyi elle yazmak için adına basın.</p>}
      actions={<Button variant="soft" icon="download" disabled={template.busy} onClick={() => void template.submit()}>{template.busy ? "Hazırlanıyor…" : "Şablonu indir"}</Button>}
    >
      <FormError error={template.error} />
      {report && <><Report report={report} /><ImportedTaxBases companyId={companyId} month={month} people={report.taxBases} /></>}
      <form className="ez-form" onSubmit={upload.submit}>
        <FileField label="Bordro dökümü ya da doldurulmuş şablon" chosen={file?.name} accept=".xlsx,.xls" hint="Dosya saklanmaz. Dosyadaki kişilerin önceki tutarları yenileriyle değişir." onChange={(event) => { upload.clearError(); setFile(event.target.files?.[0]); }} />
        <FormError error={upload.error} />
        <div className="ez-actions"><Button type="submit" icon="upload" disabled={upload.busy || !file}>{upload.busy ? "Okunuyor…" : "Yükle ve karşılaştır"}</Button></div>
      </form>
    </Section>
  );
}

const Report = ({ report: { saved, problems, warnings, monthStated } }: { report: ExternalImportReport }) => (
  <>
    <Notice role="status"><p>{saved} kişinin tutarları yazıldı.</p></Notice>
    {!monthStated && <Notice tone="warning"><p>Dosyanın hangi ayın olduğu okunamadı. Doğru ayı yüklediğinizi denetleyin; başka ayınki de tutuyor görünebilir.</p></Notice>}
    <Rows title="Yazılmayan satırlar" text={`${problems.length} satır yazılmadı:`} rows={problems} />
    <Rows title="Denetlenecek satırlar" text={`${warnings.length} satır yazıldı ama denetlenmeli:`} rows={warnings} />
  </>
);

const Rows = ({ title, text, rows }: { title: string; text: string; rows: RowMessage[] }) => rows.length > 0 && (
  <section aria-label={title}>
    <Notice tone="warning">
      <p>{text}</p>
      <ul>{rows.map(({ row, message }) => <li key={`${row}-${message}`}>{row}. satır: {message}</li>)}</ul>
    </Notice>
  </section>
);
