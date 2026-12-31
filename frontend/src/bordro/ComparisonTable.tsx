import type { ComparisonLine, StatementLine } from "../api/payroll";
import { Badge } from "../ui/Badge";
import { formatMoney } from "../ui/money";
import { lines as names } from "./labels";

/** Bazı programlar iki payı tek sütunda verir; o zaman ayrı satırları, ayrı verince de toplamı eksik sayılmaz. */
const together: StatementLine = "EmployerPremiumAndUnemployment";
const apart: StatementLine[] = ["EmployerPremium", "EmployerUnemployment"];

const findMissing = (lines: ComparisonLine[]) => {
  const written = new Set(lines.filter(({ external }) => external !== null).map(({ line }) => line));
  return lines.map(({ line }) => line).filter((line) => !written.has(line) && line !== together && !(written.has(together) && apart.includes(line)));
};

/** Yalnız müşavirin programında tutarı yazılmış kalemler; yazılmayanlar altta adıyla söylenir. */
export function ComparisonTable({ lines }: { lines: ComparisonLine[] }) {
  if (lines.length === 0) return <p>Bordro hesaplanamadığı için karşılaştırılamıyor.</p>;
  const missing = findMissing(lines);
  return (
    <div className="ez-table-wrap">
      <table className="ez-table ez-table--stack">
        <caption>Karşılaştırma <span className="ez-meta">(kalem başına 5 kuruşa kadar fark sayılmaz)</span></caption>
        <thead><tr><th scope="col">Kalem</th><th scope="col">Ekipzen</th><th scope="col">Müşavirin programı</th><th scope="col">Fark</th></tr></thead>
        <tbody>
          {lines.flatMap(({ line, calculated, external, differs }) => (external === null ? [] : [(
            <tr key={line}>
              <td>{names[line]}</td>
              <td data-label="Ekipzen" className="ez-amount">{formatMoney(calculated)}</td>
              <td data-label="Müşavirin programı" className="ez-amount">{formatMoney(external)}</td>
              <td>{differs ? <Badge tone="danger">{formatMoney(external - calculated)}</Badge> : <Badge tone="success">Tutuyor</Badge>}</td>
            </tr>
          )]))}
        </tbody>
      </table>
      {missing.length > 0 && <p className="ez-meta">Müşavirin dosyasında olmadığı için karşılaştırılmayan: {missing.map((line) => names[line]).join(", ")}.</p>}
    </div>
  );
}
