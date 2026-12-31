import { useRef } from "react";
import { previewImport, readColumns, type ImportChoices, type ImportColumns, type ImportField, type ImportRow, type Mapping } from "../../api/employeeImport";
import { Button } from "../../ui/Button";
import { SelectField } from "../../ui/Field";
import { FormError, useSubmit } from "../../ui/form";
import { assign, importFields, missingFields } from "./mapping";

const HEADER_SEARCH = 20;

type Props = {
  companyId: number;
  file: Blob;
  columns: ImportColumns;
  mapping: Mapping;
  /** Önizlemeden dönüldüyse orada seçilenler. */
  choices: ImportChoices;
  onMap: (mapping: Mapping) => void;
  onRead: (file: Blob, columns: ImportColumns) => void;
  onPreview: (rows: ImportRow[]) => void;
  onBack: () => void;
};

/** Hangi sütunun ne olduğu. Tanınanlar seçili gelir. */
export function ColumnsStep({ companyId, file, columns, mapping, choices, onMap, onRead, onPreview, onBack }: Props) {
  const wanted = useRef<{ sheet: string; headerRow?: number }>(columns);
  const reading = useSubmit(async () => onRead(file, await readColumns(companyId, file, { sheet: wanted.current.sheet, headerRow: wanted.current.headerRow })));
  const preview = useSubmit(async () =>
    onPreview(await previewImport(companyId, { file, sheet: columns.sheet, headerRow: columns.headerRow, mapping, choices })));
  const busy = reading.busy || preview.busy;
  const missing = missingFields(mapping);

  const read = (sheet: string, headerRow?: number) => {
    wanted.current = { sheet, headerRow };
    void reading.submit();
  };

  return (
    <form className="ez-form" onSubmit={preview.submit}>
      <p>Tanınan sütunlar seçili geldi. Kalanını siz seçin; seçilmeyen sütun aktarılmaz.</p>
      <div className="ez-grid">
        {columns.sheets.length > 1 && (
          <SelectField label="Sayfa" disabled={busy} value={columns.sheet} onChange={(event) => read(event.target.value)}>
            {columns.sheets.map((sheet) => <option key={sheet} value={sheet}>{sheet}</option>)}
          </SelectField>
        )}
        <SelectField label="Başlıkların satırı" disabled={busy} value={columns.headerRow} onChange={(event) => read(columns.sheet, Number(event.target.value))}>
          {Array.from({ length: Math.max(HEADER_SEARCH, columns.headerRow) }, (_, index) => <option key={index}>{index + 1}</option>)}
        </SelectField>
      </div>
      <div className="ez-table-wrap">
        <table className="ez-table">
          <thead><tr><th scope="col">Dosyadaki sütun</th><th scope="col" className="ez-wide">Örnek</th><th scope="col">Karşılığı</th></tr></thead>
          <tbody>
            {columns.columns.map(({ index, header, example }) => (
              <tr key={index}>
                <td>{header ?? <span className="ez-meta">Başlıksız ({index + 1}. sütun)</span>}</td>
                <td className="ez-wide">{example}</td>
                <td>
                  <select
                    className="ez-input"
                    aria-label={`${header ?? `${index + 1}. sütun`} karşılığı`}
                    value={mapping[index] ?? ""}
                    onChange={(event) => onMap(assign(mapping, index, (event.target.value || null) as ImportField | null))}
                  >
                    <option value="">Aktarma</option>
                    {importFields.map(({ name, label }) => <option key={name} value={name}>{label}</option>)}
                  </select>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {missing.length > 0 && <p role="status">Devam etmek için şunların sütununu da seçin: {missing.join(", ")}.</p>}
      <FormError error={reading.error ?? preview.error} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy || missing.length > 0}>{preview.busy ? "Denetleniyor…" : "Önizle"}</Button>
        <Button variant="quiet" disabled={busy} onClick={onBack}>Başka dosya seç</Button>
      </div>
    </form>
  );
}
