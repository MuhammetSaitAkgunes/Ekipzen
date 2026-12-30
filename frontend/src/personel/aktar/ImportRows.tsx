import type { ReactNode } from "react";
import { Link } from "react-router";
import type { ImportRow } from "../../api/employeeImport";
import { paths } from "../../paths";
import { Badge } from "../../ui/Badge";
import { formatDate } from "../../ui/dates";
import { Section } from "../../ui/Section";
import { labelOf } from "./mapping";

export const withStatus = (rows: ImportRow[], status: ImportRow["status"]) => rows.filter((row) => row.status === status);

const RowNumber = ({ row }: { row: ImportRow }) => (
  <td className="ez-row-no" data-label="Satır">{row.row} {row.isHidden && <Badge tone="warning">Gizli</Badge>}</td>
);

const nameOf = ({ firstName, lastName }: ImportRow) => [firstName, lastName].filter(Boolean).join(" ") || "Adı okunamadı";

/** Kaydedilmeyen satırlar ve nedenleri: önce hatalı, sonra zaten kayıtlı olanlar. */
export function SkippedRows({ companyId, rows }: { companyId: number; rows: ImportRow[] }) {
  const invalid = withStatus(rows, "Invalid");
  const existing = withStatus(rows, "Existing");
  return (
    <>
      {invalid.length > 0 && (
        <Section title={`Hatalı (${invalid.length})`}>
          <p className="ez-meta">Bu satırlar kaydedilmez. Dosyada düzeltip yeniden aktarabilirsiniz; kaydedilmiş olanlar ikinci kez eklenmez.</p>
          <Table heads={["Satır", "Kişi", "Sorun"]}>
            {invalid.map((row) => (
              <tr key={row.row}>
                <RowNumber row={row} />
                <td>{nameOf(row)}</td>
                <td>{row.issues.map(({ field, message }) => <p key={field + message}><strong>{labelOf(field)}:</strong> {message}</p>)}</td>
              </tr>
            ))}
          </Table>
        </Section>
      )}
      {existing.length > 0 && (
        <Section title={`Zaten kayıtlı (${existing.length})`}>
          <p className="ez-meta">Kartlarına dokunulmaz. Dosyadaki bilgi daha yeniyse kartı açıp düzeltin; ayrılıp geri dönen kişiyi kartından yeniden işe alın.</p>
          <Table heads={["Satır", "Kişi", "Neden"]}>
            {existing.map((row) => (
              <tr key={row.row}>
                <RowNumber row={row} />
                <td>{nameOf(row)}</td>
                <td>{row.note} <Link to={paths.employee(companyId, row.employeeId!)} target="_blank">Kartı aç</Link></td>
              </tr>
            ))}
          </Table>
        </Section>
      )}
    </>
  );
}

/** Ad ile soyad ayrı sütunda: tek sütundan bölünmüşse yanlış bölünen burada görülür. */
export const NewRows = ({ rows }: { rows: ImportRow[] }) => (
  <Section title={`Eklenecek (${rows.length})`} flush>
    <Table heads={["Satır", "Ad", "Soyad", "İşe giriş", "Doğum tarihi", "Görev"]} wideFrom={4}>
      {rows.map((row) => (
        <tr key={row.row}>
          <RowNumber row={row} />
          <td data-label="Ad">{row.firstName}</td>
          <td data-label="Soyad">{row.lastName} {!row.hasNationalId && <Badge tone="warning">TC eksik</Badge>}</td>
          <td data-label="İşe giriş">{row.hireDate && formatDate(row.hireDate)}</td>
          <td className="ez-wide">{row.birthDate && formatDate(row.birthDate)}</td>
          <td className="ez-wide">{row.jobTitle}</td>
        </tr>
      ))}
    </Table>
  </Section>
);

type TableProps = { heads: string[]; wideFrom?: number; children: ReactNode };

/** @param wideFrom Bu sıradan sonraki sütunlar dar ekranda görünmez. */
const Table = ({ heads, wideFrom = heads.length, children }: TableProps) => (
  <div className="ez-table-wrap">
    <table className="ez-table ez-table--stack">
      <thead><tr>{heads.map((head, index) => <th key={head} scope="col" className={index >= wideFrom ? "ez-wide" : undefined}>{head}</th>)}</tr></thead>
      <tbody>{children}</tbody>
    </table>
  </div>
);
