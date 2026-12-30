import type { ReactNode } from "react";
import { Link } from "react-router";
import type { AllGaps, EmployeeGaps } from "../api/documentGaps";
import { paths } from "../paths";
import { StatusBadge } from "../personel/StatusBadge";
import { Avatar } from "../ui/Avatar";
import { Badge } from "../ui/Badge";
import { formatDate } from "../ui/dates";
import { Empty } from "../ui/Empty";
import { SelectField } from "../ui/Field";
import { Pager } from "../ui/Pager";
import { RetryNotice } from "../ui/RetryNotice";
import { findRows, type GapFilters, type GapRow } from "./gapFilters";
import { useGapFilters } from "./useGapFilters";

const PAGE_SIZE = 50;

type Props = {
  gaps: AllGaps;
  /** Firma sütunu ve süzgeci. Tek firmanın ekranında gerekmez. */
  showCompany?: boolean;
  /** Ekrandaki liste yenilenemedi; eski hali duruyor. */
  outdated: boolean;
  busy: boolean;
  onRetry: () => void;
};

/** Eksik ve süresi dolmuş belgeler, personel personel. Süzme ve sayfalama eldeki listede yapılır. */
export function GapList({ gaps, showCompany = false, outdated, busy, onRetry }: Props) {
  const { filters, page, change } = useGapFilters(gaps);
  const rows = findRows(gaps, filters);
  const unread = gaps.companies.filter((company) => !company.available && (!filters.company || filters.company === String(company.id)));
  const pages = Math.max(1, Math.ceil(rows.length / PAGE_SIZE));
  const shown = Math.min(page, pages);

  return (
    <>
      <Filters gaps={gaps} filters={filters} showCompany={showCompany} onChange={change} />
      {(outdated || unread.length > 0) && (
        <RetryNotice busy={busy} onRetry={onRetry}>
          {outdated && <p>Liste yenilenemedi, en son okunan hali görünüyor.</p>}
          {unread.map((company) => <p key={company.id}><strong>{company.name}</strong> şu an okunamadı, eksikleri bu listede yok.</p>)}
        </RetryNotice>
      )}
      {rows.length > 0 ? (
        <>
          <Rows rows={rows.slice((shown - 1) * PAGE_SIZE, shown * PAGE_SIZE)} types={gaps.types} showCompany={showCompany} />
          <Pager page={shown} pages={pages} onPage={(next) => change("sayfa", String(next))}>{summaryOf(rows)}</Pager>
        </>
      ) : (
        <Nothing filtered={Object.values(filters).some(Boolean)} partial={unread.length > 0} />
      )}
    </>
  );
}

const summaryOf = (rows: GapRow[]) => {
  const count = (pick: (employee: EmployeeGaps) => unknown[]) => rows.reduce((sum, { employee }) => sum + pick(employee).length, 0);
  return `${rows.length} personel, ${count((e) => e.missing)} eksik, ${count((e) => e.expired)} süresi dolmuş belge`;
};

type FiltersProps = { gaps: AllGaps; filters: GapFilters; showCompany: boolean; onChange: (name: string, value: string) => void };

const Filters = ({ gaps, filters, showCompany, onChange }: FiltersProps) => (
  <div role="search" className="ez-filters">
    {showCompany && (
      <SelectField label="Firma" value={filters.company} onChange={(event) => onChange("firma", event.target.value)}>
        <option value="">Bütün firmalar</option>
        {gaps.companies.map((company) => <option key={company.id} value={company.id}>{company.name}</option>)}
      </SelectField>
    )}
    <SelectField label="Durum" value={filters.kind} onChange={(event) => onChange("durum", event.target.value)}>
      <option value="">Hepsi</option>
      <option value="eksik">Eksik</option>
      <option value="suresi-dolmus">Süresi dolmuş</option>
    </SelectField>
    <SelectField label="Belge" value={filters.type} onChange={(event) => onChange("belge", event.target.value)}>
      <option value="">Bütün zorunlu belgeler</option>
      {gaps.types.map((type) => <option key={type.code} value={type.code}>{type.name}</option>)}
    </SelectField>
    <SelectField label="Personel" value={filters.staff} onChange={(event) => onChange("personel", event.target.value)}>
      <option value="">Hepsi</option>
      <option value="calisan">Çalışanlar</option>
      <option value="ayrilan">Ayrılanlar</option>
    </SelectField>
  </div>
);

/** Okunamayan firma varken "eksik yok" denmez. */
function Nothing({ filtered, partial }: { filtered: boolean; partial: boolean }) {
  const [title, text] = filtered
    ? ["Seçime uyan belge yok", "Süzgeçleri değiştirin."]
    : ["Eksik ya da süresi dolmuş belge yok", "Kayıtlı personelin zorunlu belgeleri dosyasında."];
  return (
    <Empty title={partial ? "Okunan firmalarda gösterilecek belge yok" : title}>
      <p>{partial ? "Okunamayan firma için yeniden deneyin." : text}</p>
    </Empty>
  );
}

type RowsProps = { rows: GapRow[]; types: AllGaps["types"]; showCompany: boolean };

const Rows = ({ rows, types, showCompany }: RowsProps) => (
  <div className="ez-table-wrap">
    <table className="ez-table ez-table--top ez-table--stack">
      <thead>
        <tr>
          <th scope="col">Personel</th>
          {showCompany && <th scope="col">Firma</th>}
          <th scope="col">Belgeler</th>
        </tr>
      </thead>
      <tbody>
        {rows.map(({ company, employee }) => <Row key={`${company.id}-${employee.id}`} company={company} employee={employee} types={types} showCompany={showCompany} />)}
      </tbody>
    </table>
  </div>
);

function Row({ company, employee, types, showCompany }: GapRow & Pick<RowsProps, "types" | "showCompany">) {
  const name = `${employee.firstName} ${employee.lastName}`;
  return (
    <tr>
      <td>
        <div className="ez-who">
          <Avatar name={name} look="small" />
          <div>
            <Link to={paths.employee(company.id, employee.id)}>{name}</Link>
            {employee.terminationDate && <StatusBadge terminationDate={employee.terminationDate} />}
          </div>
        </div>
      </td>
      {showCompany && <td>{company.name}</td>}
      <td><Documents employee={employee} types={types} /></td>
    </tr>
  );
}

/** Her belge kendi işaretiyle: olmayan boş çerçeve, dolan uyarı. */
function Documents({ employee: { missing, expired }, types }: { employee: EmployeeGaps; types: AllGaps["types"] }) {
  const nameOf = (code: string) => types.find((type) => type.code === code)?.name ?? code;
  return (
    <>
      {missing.length > 0 && <Kind name="Eksik">{missing.map((code) => <li key={code}><Badge tone="warning" icon="missing">{nameOf(code)}</Badge></li>)}</Kind>}
      {expired.length > 0 && <Kind name="Süresi dolmuş">{expired.map(({ type, expiresOn }) => <li key={type}><Badge tone="danger">{nameOf(type)} ({formatDate(expiresOn)})</Badge></li>)}</Kind>}
    </>
  );
}

const Kind = ({ name, children }: { name: string; children: ReactNode }) => <div className="ez-kind"><span className="ez-meta">{name}</span><ul className="ez-chips">{children}</ul></div>;
