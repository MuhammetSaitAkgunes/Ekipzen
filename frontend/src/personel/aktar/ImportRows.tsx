import type { ReactNode } from "react";
import { Link } from "react-router";
import type { ImportField, ImportIssue, ImportRow } from "../../api/employeeImport";
import { bases } from "../../hesap/labels";
import { formatSince } from "../../hesap/starts";
import { paths } from "../../paths";
import { Badge } from "../../ui/Badge";
import { formatDate } from "../../ui/dates";
import { formatMoney } from "../../ui/money";
import { Section } from "../../ui/Section";
import { labelOf } from "./mapping";

export const withStatus = (rows: ImportRow[], status: ImportRow["status"]) => rows.filter((row) => row.status === status);

const RowNumber = ({ row }: { row: ImportRow }) => (
  <td className="ez-fit" data-label="Satır">{row.row} {row.isHidden && <Badge tone="warning">Gizli</Badge>}</td>
);

const nameOf = ({ firstName, lastName }: ImportRow) => [firstName, lastName].filter(Boolean).join(" ") || "Adı okunamadı";

/** Kim olduğu kesin değilse kart da yoktur. */
const CardLink = ({ companyId, row }: { companyId: number; row: ImportRow }) =>
  row.employeeId === null ? null : <Link to={paths.employee(companyId, row.employeeId)} target="_blank">Kartı aç</Link>;

const Issues = ({ issues }: { issues: ImportIssue[] }) =>
  issues.map(({ field, message }) => <p key={field + message}><strong>{labelOf(field)}:</strong> {message}</p>);

const Differences = ({ row: { differences } }: { row: ImportRow }) =>
  differences.length === 0 ? null : <p><strong>Kayıtlıyla uyuşmuyor, alınmaz:</strong> {differences.map(labelOf).join(", ")}</p>;

/** Kendi sütunu olan alanlar yinelenmez. */
const shownApart: ImportField[] = ["FirstName", "LastName", "HireDate"];

/** Yazılan bilgilerin adları; kaymış bir sütunu belli edecek olanlar değeriyle. */
const describeWritten = ({ written, birthDate, jobTitle, occupation }: ImportRow) => {
  const values: Partial<Record<ImportField, string | null | undefined>> = {
    BirthDate: birthDate && formatDate(birthDate), JobTitle: jobTitle, OccupationCode: occupation && `${occupation.code} ${occupation.name}`,
  };
  return written.filter((field) => !shownApart.includes(field)).map((field) => (values[field] ? `${labelOf(field)} (${values[field]})` : labelOf(field))).join(", ");
};

const Wage = ({ row: { wage } }: { row: ImportRow }) =>
  wage && <><p>{formatMoney(wage.amount)} {bases[wage.basis].toLocaleLowerCase("tr")}</p><p className="ez-meta">{formatSince(wage.effectiveFrom)}</p></>;

/** Hiçbir şey yazılmayan satırlar ve nedenleri: önce hatalı, sonra zaten kayıtlı olanlar. */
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
                <td><Issues issues={row.issues} /></td>
              </tr>
            ))}
          </Table>
        </Section>
      )}
      {existing.length > 0 && (
        <Section title={`Zaten kayıtlı (${existing.length})`}>
          <p className="ez-meta">Bu satırlardan bir şey yazılmaz. Dosyadaki bilgi daha yeniyse kartı açıp düzeltin; ayrılıp geri dönen kişiyi kartından yeniden işe alın.</p>
          <Table heads={["Satır", "Kişi", "Neden"]}>
            {existing.map((row) => (
              <tr key={row.row}>
                <RowNumber row={row} />
                <td>{nameOf(row)}</td>
                <td>{row.note} <CardLink companyId={companyId} row={row} /><Differences row={row} /><Issues issues={row.notices} /></td>
              </tr>
            ))}
          </Table>
        </Section>
      )}
    </>
  );
}

/** Karttaki ad dosyadakinden farklı: kişi hangi karta yazılacağını görmeli; not o adı taşır. */
const isRenamed = ({ differences }: ImportRow) => differences.includes("FirstName") || differences.includes("LastName");

/** Kayıtlı kişilerin dolacak bilgileri. Dolu alan hiç değişmez. */
export const CompletedRows = ({ companyId, rows }: { companyId: number; rows: ImportRow[] }) => rows.length > 0 && (
  <Section title={`Tamamlanacak (${rows.length})`}>
    <p className="ez-meta">Bu kişiler kayıtlı. Yalnız boş bilgileri dolar; kartında ya da ücretinde yazılı olan değişmez.</p>
    <Table heads={["Satır", "Kişi", "Dolacak bilgiler", "Ücret"]}>
      {rows.map((row) => (
        <tr key={row.row}>
          <RowNumber row={row} />
          <td>
            {nameOf(row)} <CardLink companyId={companyId} row={row} />
            {isRenamed(row) && <p className="ez-meta">{row.note}</p>}
          </td>
          <td>{describeWritten(row)}<Differences row={row} /><Issues issues={row.notices} /></td>
          <td className="ez-fit"><Wage row={row} /></td>
        </tr>
      ))}
    </Table>
  </Section>
);

type NewProps = {
  rows: ImportRow[];
  disabled: boolean;
  /** Ad ile soyad tek sütundan geldiyse yanlış bölüneni düzeltir. */
  onSplit?: (row: number, surnameWords: number) => void;
};

/** Ad ile soyad ayrı sütunda: tek sütundan bölünmüşse yanlış bölünen burada görülür ve düzeltilir. */
export const NewRows = ({ rows, disabled, onSplit }: NewProps) => rows.length > 0 && (
  <Section title={`Eklenecek (${rows.length})`} flush>
    <Table heads={["Satır", "Ad", "Soyad", "İşe giriş", "Öteki bilgiler", "Ücret"]}>
      {rows.map((row) => (
        <tr key={row.row}>
          <RowNumber row={row} />
          <td data-label="Ad">{row.firstName}</td>
          <td data-label="Soyad"><Surname row={row} disabled={disabled} onSplit={onSplit} /> {!row.hasNationalId && <Badge tone="warning">TC eksik</Badge>}</td>
          <td data-label="İşe giriş">{row.hireDate && formatDate(row.hireDate)}</td>
          <td>{describeWritten(row)}<Issues issues={row.notices} /></td>
          <td className="ez-fit"><Wage row={row} /></td>
        </tr>
      ))}
    </Table>
  </Section>
);

function Surname({ row, disabled, onSplit }: { row: ImportRow } & Omit<NewProps, "rows">) {
  const words = `${row.firstName} ${row.lastName}`.split(" ");
  if (!onSplit || words.length < 3) return row.lastName;
  return (
    <select
      className="ez-input"
      aria-label={`${nameOf(row)}: soyadı`}
      disabled={disabled}
      value={row.lastName!.split(" ").length}
      onChange={(event) => onSplit(row.row, Number(event.target.value))}
    >
      {words.slice(1).map((_, index) => <option key={index} value={index + 1}>{words.slice(-(index + 1)).join(" ")}</option>)}
    </select>
  );
}

/** Kaydedilen kişilerde sonradan bakılması gerekenler. */
export function CheckRows({ companyId, rows }: { companyId: number; rows: ImportRow[] }) {
  const noted = rows.filter(({ notices, differences }) => notices.length + differences.length > 0);
  if (noted.length === 0) return null;
  return (
    <Section title={`Bakmanız gerekenler (${noted.length})`}>
      <Table heads={["Satır", "Kişi", "Neden"]}>
        {noted.map((row) => (
          <tr key={row.row}>
            <RowNumber row={row} />
            <td>{nameOf(row)} <CardLink companyId={companyId} row={row} /></td>
            <td><Differences row={row} /><Issues issues={row.notices} /></td>
          </tr>
        ))}
      </Table>
    </Section>
  );
}

const Table = ({ heads, children }: { heads: string[]; children: ReactNode }) => (
  <div className="ez-table-wrap">
    <table className="ez-table ez-table--stack ez-table--top">
      <thead><tr>{heads.map((head) => <th key={head} scope="col">{head}</th>)}</tr></thead>
      <tbody>{children}</tbody>
    </table>
  </div>
);
