import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { isOutcomeUnknown, type ApiError } from "../../api/client";
import { importEmployees, useImportPreview, type ImportChoices, type ImportRow, type ImportSelection } from "../../api/employeeImport";
import { reloadPay } from "../../api/pay";
import { Button } from "../../ui/Button";
import { FormError, toApiError, useSubmit } from "../../ui/form";
import { Notice } from "../../ui/Notice";
import { ChoicesPanel } from "./ChoicesPanel";
import { CompletedRows, NewRows, SkippedRows, withStatus } from "./ImportRows";
import { hasWage } from "./mapping";

type Props = {
  companyId: number;
  selection: ImportSelection;
  /** Sütunlardan geçerken gelen önizleme. */
  rows: ImportRow[];
  onChoose: (choices: ImportChoices) => void;
  onSaved: (rows: ImportRow[]) => void;
  onBack: () => void;
};

export function PreviewStep({ companyId, selection, rows: first, onChoose, onSaved, onBack }: Props) {
  // Önizlemeyle birlikte doğar; bağlantı koptuğunda yinelenen gönderim aynı numarayı taşır.
  const [requestId] = useState(() => crypto.randomUUID());
  const [opened] = useState({ rows: first, choices: selection.choices });
  const preview = useImportPreview(companyId, selection, requestId, opened);
  const queryClient = useQueryClient();
  const { busy, error, submit } = useSubmit(async () => {
    const saved = await importEmployees(companyId, selection, requestId);
    void queryClient.invalidateQueries({ queryKey: ["employees", companyId] });
    void queryClient.invalidateQueries({ queryKey: ["employee", companyId] });
    void reloadPay(queryClient, companyId);
    onSaved(saved);
  });

  const { mapping, choices } = selection;
  const rows = preview.data ?? first;
  const count = withStatus(rows, "New").length + withStatus(rows, "Completing").length;
  const isMonthMissing = hasWage(mapping) && !choices.bulk.wageFrom;
  // Ekrandaki satırlar son seçimin sonucu değilse kişi görmediğini onaylardı.
  const isStale = preview.isPlaceholderData || preview.isError;
  const split = (row: number, words: number) => onChoose({ ...choices, surnameWords: { ...choices.surnameWords, [row]: words } });

  return (
    <>
      <Summary rows={rows} isChecking={preview.isPlaceholderData} />
      <ChoicesPanel companyId={companyId} hasWage={hasWage(mapping)} bulk={choices.bulk} disabled={busy} onChange={(bulk) => onChoose({ ...choices, bulk })} />
      <SkippedRows companyId={companyId} rows={rows} />
      <CompletedRows companyId={companyId} rows={withStatus(rows, "Completing")} />
      <NewRows rows={withStatus(rows, "New")} disabled={busy} onSplit={Object.values(mapping).includes("FullName") ? split : undefined} />
      <SaveError error={error} />
      {isMonthMissing && <p>Kaydetmek için yukarıdan ücretin geçerli olduğu ilk ayı seçin.</p>}
      <PreviewError error={preview.error} onRetry={() => void preview.refetch()} />
      <div className="ez-actions">
        <Button disabled={busy || isStale || isMonthMissing || count === 0} onClick={() => void submit()}>
          {busy ? "Kaydediliyor…" : `${count} kişiyi kaydet`}
        </Button>
        <Button variant="quiet" disabled={busy} onClick={onBack}>Sütunlara dön</Button>
      </div>
    </>
  );
}

/** Kaydedilse ne olacağı, tek cümlede. */
function Summary({ rows, isChecking }: { rows: ImportRow[]; isChecking: boolean }) {
  const completed = withStatus(rows, "Completing").length;
  const wages = rows.filter(({ wage }) => wage).length;
  const hidden = rows.filter((row) => row.isHidden).length;
  return (
    <>
      <p role="status">
        {rows.length} satır okundu: {withStatus(rows, "New").length} kişi eklenecek
        {completed > 0 && `, ${completed} kişinin boş bilgileri tamamlanacak`}
        {wages > 0 && `, ${wages} ücret yazılacak`}. {isChecking ? "Seçiminize göre yenileniyor…" : "Henüz hiçbir şey kaydedilmedi."}
      </p>
      {hidden > 0 && (
        <Notice tone="warning">
          <p>{hidden} satır Excel'de gizli ya da süzülmüş; aşağıda "Gizli" diye işaretli, onlar da aktarılır. İstemiyorsanız dosyadan silip yeniden seçin.</p>
        </Notice>
      )}
    </>
  );
}

/** Seçimden sonra yenilenemeyen önizleme. */
const PreviewError = ({ error, onRetry }: { error: Error | null; onRetry: () => void }) => error && (
  <>
    <FormError error={toApiError(error)} />
    <Button variant="soft" onClick={onRetry}>Yeniden dene</Button>
  </>
);

const SaveError = ({ error }: { error: ApiError | undefined }) => (error && isOutcomeUnknown(error)
  ? <Notice tone="danger" role="alert"><p>{error.message} Kaydın yazılıp yazılmadığı belli değil. Yeniden Kaydet'e basın; kimse ikinci kez eklenmez.</p></Notice>
  : <FormError error={error} />);
