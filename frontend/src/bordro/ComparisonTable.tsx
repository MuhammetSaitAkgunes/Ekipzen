import type { ComparisonLine } from "../api/payroll";
import { Badge } from "../ui/Badge";
import { formatMoney } from "../ui/money";
import { lines as names } from "./labels";

/** Yalnız müşavirin programında tutarı yazılmış kalemler. */
export function ComparisonTable({ lines }: { lines: ComparisonLine[] }) {
  if (lines.length === 0) return <p className="ez-hint">Bordro hesaplanamadığı için karşılaştırılamıyor.</p>;
  return (
    <div className="ez-table-wrap">
      <table className="ez-table ez-table--stack">
        <caption className="ez-hint">Kalem başına 5 kuruşa kadar fark görmezden gelinir.</caption>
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
    </div>
  );
}
