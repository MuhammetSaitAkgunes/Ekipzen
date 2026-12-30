import { useState } from "react";
import { MAX_FILE_MB, readColumns, type ImportColumns } from "../../api/employeeImport";
import { paths } from "../../paths";
import { Button, ButtonLink } from "../../ui/Button";
import { FileField } from "../../ui/Field";
import { FormError, useSubmit } from "../../ui/form";

type Props = { companyId: number; onRead: (file: Blob, columns: ImportColumns) => void };

export function FileStep({ companyId, onRead }: Props) {
  const [file, setFile] = useState<File>();
  const tooBig = file !== undefined && file.size > MAX_FILE_MB * 1024 * 1024;

  const { busy, error, submit, clearError } = useSubmit(async () => {
    // Bellekteki kopya: dosya bu arada Excel'de değişirse önizlenen ile kaydedilen ayrılmaz.
    const copy = new Blob([await file!.arrayBuffer()]);
    onRead(copy, await readColumns(companyId, copy));
  });

  return (
    <form className="ez-section ez-section--form ez-form" onSubmit={submit}>
      <FileField
        label="Excel dosyası"
        chosen={file?.name}
        accept=".xlsx,.xls"
        hint={`Başlıkları olan bir personel listesi. En çok 2000 kişi ve ${MAX_FILE_MB} MB.`}
        error={tooBig ? `Dosya ${MAX_FILE_MB} MB'tan büyük. Yalnız personel listesini yeni bir dosyaya kopyalayın.` : undefined}
        onChange={(event) => { clearError(); setFile(event.target.files?.[0]); }}
      />
      <FormError error={error} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy || !file || tooBig}>{busy ? "Okunuyor…" : "Devam"}</Button>
        <ButtonLink variant="quiet" to={paths.employees(companyId)}>Vazgeç</ButtonLink>
      </div>
    </form>
  );
}
