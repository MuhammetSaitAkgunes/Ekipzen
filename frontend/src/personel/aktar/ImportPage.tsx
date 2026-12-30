import { useState } from "react";
import type { ImportColumns, ImportRow, Mapping } from "../../api/employeeImport";
import { useOpenCompany } from "../../firma/CompanyFrame";
import { paths } from "../../paths";
import { Button, ButtonLink } from "../../ui/Button";
import { Hero } from "../../ui/Hero";
import { Icon } from "../../ui/Icon";
import { Notice } from "../../ui/Notice";
import { ColumnsStep } from "./ColumnsStep";
import { FileStep } from "./FileStep";
import { SkippedRows, withStatus } from "./ImportRows";
import { recognized } from "./mapping";
import { PreviewStep } from "./PreviewStep";

type Opened = { file: Blob; columns: ImportColumns; mapping: Mapping };

/**
 * Dosya, sütunlar, önizleme, sonuç. Dosya yalnız bu sayfanın belleğindedir: sunucu saklamaz, sayfa
 * kapanınca kaybolur.
 */
export function ImportPage() {
  const { id: companyId } = useOpenCompany();
  const [opened, setOpened] = useState<Opened>();
  const [preview, setPreview] = useState<ImportRow[]>();
  const [saved, setSaved] = useState<ImportRow[]>();

  const startOver = () => {
    setOpened(undefined);
    setPreview(undefined);
    setSaved(undefined);
  };

  const stage = [opened, preview, saved].filter(Boolean).length;
  const step = () => {
    const open = (file: Blob, columns: ImportColumns) => setOpened({ file, columns, mapping: recognized(columns.columns) });
    if (saved) return <Saved companyId={companyId} rows={saved} onAgain={startOver} />;
    if (!opened) return <FileStep companyId={companyId} onRead={open} />;

    const { file, columns, mapping } = opened;
    if (preview) {
      const selection = { file, sheet: columns.sheet, headerRow: columns.headerRow, mapping };
      return <PreviewStep companyId={companyId} selection={selection} rows={preview} onSaved={setSaved} onBack={() => setPreview(undefined)} />;
    }

    return (
      <ColumnsStep
        companyId={companyId}
        file={file}
        columns={columns}
        mapping={mapping}
        onMap={(next) => setOpened({ ...opened, mapping: next })}
        onRead={open}
        onPreview={setPreview}
        onBack={startOver}
      />
    );
  };

  return (
    <>
      <Hero title="Excel'den personel aktar" back={{ to: paths.employees(companyId), text: "Personel" }} foot={<Stages current={stage} />} />
      {step()}
    </>
  );
}

const stages = ["Dosya", "Sütunlar", "Önizleme", "Sonuç"];

const Stages = ({ current }: { current: number }) => (
  <ol className="ez-stages" aria-label="Adımlar">
    {stages.map((name, index) => (
      <li key={name} aria-current={index === current ? "step" : undefined} className={index < current ? "is-done" : undefined}>
        <span>{index < current ? <Icon name="check" size={16} /> : index + 1}</span>{name}
      </li>
    ))}
  </ol>
);

function Saved({ companyId, rows, onAgain }: { companyId: number; rows: ImportRow[]; onAgain: () => void }) {
  const added = withStatus(rows, "Added").length;
  const skipped = rows.length - added;
  return (
    <>
      <Notice role="status"><p>{added} kişi eklendi.{skipped > 0 && ` ${skipped} satır eklenmedi, nedenleri aşağıda.`}</p></Notice>
      <div className="ez-actions">
        <ButtonLink icon="team" to={paths.employees(companyId)}>Personel listesi</ButtonLink>
        <Button variant="quiet" onClick={onAgain}>Başka dosya aktar</Button>
      </div>
      <SkippedRows companyId={companyId} rows={rows} />
    </>
  );
}
