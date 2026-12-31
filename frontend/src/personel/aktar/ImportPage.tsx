import { useState } from "react";
import { noChoices, type ImportChoices, type ImportColumns, type ImportRow, type Mapping } from "../../api/employeeImport";
import { useOpenCompany } from "../../firma/CompanyFrame";
import { paths } from "../../paths";
import { Hero } from "../../ui/Hero";
import { Icon } from "../../ui/Icon";
import { ColumnsStep } from "./ColumnsStep";
import { FileStep } from "./FileStep";
import { recognized } from "./mapping";
import { PreviewStep } from "./PreviewStep";
import { SavedStep } from "./SavedStep";

type Opened = { file: Blob; columns: ImportColumns; mapping: Mapping; choices: ImportChoices };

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
    const open = (file: Blob, columns: ImportColumns) => setOpened({ file, columns, mapping: recognized(columns.columns), choices: noChoices });
    if (saved) return <SavedStep companyId={companyId} rows={saved} onAgain={startOver} />;
    if (!opened) return <FileStep companyId={companyId} onRead={open} />;

    const { file, columns, mapping, choices } = opened;
    if (preview) {
      const selection = { file, sheet: columns.sheet, headerRow: columns.headerRow, mapping, choices };
      return (
        <PreviewStep
          companyId={companyId}
          selection={selection}
          rows={preview}
          onChoose={(next) => setOpened({ ...opened, choices: next })}
          onSaved={setSaved}
          onBack={() => setPreview(undefined)}
        />
      );
    }

    return (
      <ColumnsStep
        companyId={companyId}
        file={file}
        columns={columns}
        mapping={mapping}
        choices={choices}
        // Ad başka sütundan gelirse kelime sayıları başka adların olurdu.
        onMap={(next) => setOpened({ ...opened, mapping: next, choices: { ...choices, surnameWords: {} } })}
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
