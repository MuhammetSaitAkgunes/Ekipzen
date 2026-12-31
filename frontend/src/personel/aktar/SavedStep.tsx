import type { ImportRow } from "../../api/employeeImport";
import { paths } from "../../paths";
import { Button, ButtonLink } from "../../ui/Button";
import { Notice } from "../../ui/Notice";
import { CheckRows, SkippedRows, withStatus } from "./ImportRows";

/** Ne yazıldığı ve kişinin sonradan bakması gerekenler. */
export function SavedStep({ companyId, rows, onAgain }: { companyId: number; rows: ImportRow[]; onAgain: () => void }) {
  const added = withStatus(rows, "Added");
  const completed = withStatus(rows, "Completed");
  const wages = rows.filter(({ wage }) => wage).length;
  const skipped = rows.length - added.length - completed.length;
  const done = [
    `${added.length} kişi eklendi`,
    completed.length > 0 && `${completed.length} kişinin boş bilgileri tamamlandı`,
    wages > 0 && `${wages} ücret yazıldı`,
  ].filter(Boolean).join(", ");
  return (
    <>
      <Notice role="status"><p>{done}.{skipped > 0 && ` ${skipped} satırdan bir şey yazılmadı, nedenleri aşağıda.`}</p></Notice>
      <div className="ez-actions">
        <ButtonLink icon="team" to={paths.employees(companyId)}>Personel listesi</ButtonLink>
        <Button variant="quiet" onClick={onAgain}>Başka dosya aktar</Button>
      </div>
      <SkippedRows companyId={companyId} rows={rows} />
      <CheckRows companyId={companyId} rows={[...added, ...completed]} />
    </>
  );
}
