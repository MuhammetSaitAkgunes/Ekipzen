import { formatMoney } from "../ui/money";

/** @property isTotal Kendinden öncekilerin sonucu; kalın yazılır. */
export type AmountRow = { name: string; amount: number; isTotal?: boolean };

/** Kalemler ve tutarları. Çalışanın gördüğü bordro da aynı biçimdedir. */
export const AmountsTable = ({ title, rows }: { title: string; rows: AmountRow[] }) => (
  <div className="ez-table-wrap">
    <table className="ez-table">
      <caption className="ez-hint">{title}</caption>
      <thead className="ez-sr"><tr><th scope="col">Kalem</th><th scope="col">Tutar</th></tr></thead>
      <tbody>
        {rows.map(({ name, amount, isTotal }) => (
          <tr key={name}>
            <td>{isTotal ? <strong>{name}</strong> : name}</td>
            <td className="ez-amount">{isTotal ? <strong>{formatMoney(amount)}</strong> : formatMoney(amount)}</td>
          </tr>
        ))}
      </tbody>
    </table>
  </div>
);
