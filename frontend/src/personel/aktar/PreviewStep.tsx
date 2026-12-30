import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { isOutcomeUnknown } from "../../api/client";
import { importEmployees, type ImportRow, type ImportSelection } from "../../api/employeeImport";
import { Button } from "../../ui/Button";
import { FormError, useSubmit } from "../../ui/form";
import { Notice } from "../../ui/Notice";
import { NewRows, SkippedRows, withStatus } from "./ImportRows";

type Props = {
  companyId: number;
  selection: ImportSelection;
  rows: ImportRow[];
  onSaved: (rows: ImportRow[]) => void;
  onBack: () => void;
};

export function PreviewStep({ companyId, selection, rows, onSaved, onBack }: Props) {
  // Önizlemeyle birlikte doğar; bağlantı koptuğunda yinelenen gönderim aynı numarayı taşır.
  const [requestId] = useState(() => crypto.randomUUID());
  const queryClient = useQueryClient();
  const added = withStatus(rows, "New");
  const hidden = rows.filter((row) => row.isHidden).length;
  const { busy, error, submit } = useSubmit(async () => {
    const saved = await importEmployees(companyId, selection, requestId);
    void queryClient.invalidateQueries({ queryKey: ["employees", companyId] });
    onSaved(saved);
  });

  return (
    <>
      <p role="status">{rows.length} satır okundu, {added.length} kişi eklenecek. Henüz hiçbir şey kaydedilmedi.</p>
      {hidden > 0 && (
        <Notice tone="warning">
          <p>{hidden} satır Excel'de gizli ya da süzülmüş; aşağıda "Gizli" diye işaretli, onlar da aktarılır. İstemiyorsanız dosyadan silip yeniden seçin.</p>
        </Notice>
      )}
      <SkippedRows companyId={companyId} rows={rows} />
      {added.length > 0 && <NewRows rows={added} />}
      {error && isOutcomeUnknown(error)
        ? <Notice tone="danger" role="alert"><p>{error.message} Kaydın yazılıp yazılmadığı belli değil. Yeniden Kaydet'e basın; kimse ikinci kez eklenmez.</p></Notice>
        : <FormError error={error} />}
      <div className="ez-actions">
        <Button disabled={busy || added.length === 0} onClick={() => void submit()}>
          {busy ? "Kaydediliyor…" : `${added.length} kişiyi kaydet`}
        </Button>
        <Button variant="quiet" disabled={busy} onClick={onBack}>Sütunlara dön</Button>
      </div>
    </>
  );
}
