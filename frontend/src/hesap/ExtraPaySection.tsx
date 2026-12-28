import { Link } from "react-router";
import type { LeaveOwner } from "../api/leaves";
import { useEmployeePay, type EmployeePay, type PayLine } from "../api/pay";
import type { Month } from "../api/timesheets";
import { paths } from "../paths";
import { Loaded } from "../ui/Loaded";
import { formatMoney } from "../ui/money";
import { Section } from "../ui/Section";
import { bases, formatQuantity, formatRate, notices, payItems, sources } from "./labels";

/** Puantajdaki çalışmanın aylık ücrete eklediği kazançlar: miktar, uygulanan oran, kaynağı ve tutar. */
export function ExtraPaySection({ owner, month }: { owner: LeaveOwner; month: Month }) {
  const pay = useEmployeePay(owner, month);
  return (
    <Section title="Ek kazançlar">
      <p className="ez-hint">Bu bir bordro değildir. Aylık ücrete eklenen kazançları gösterir; vergi, prim ve kesinti içermez.</p>
      <Loaded query={pay}>
        {(data) => (
          <>
            <Notices owner={owner} found={data.notices} />
            {data.lines.length === 0 ? <p>Bu ay ücrete eklenecek çalışma yok.</p> : <Lines pay={data} />}
          </>
        )}
      </Loaded>
    </Section>
  );
}

function Notices({ owner: { companyId, employeeId }, found }: { owner: LeaveOwner; found: EmployeePay["notices"] }) {
  if (found.length === 0) return null;
  return (
    <div className="ez-form-warning">
      <ul>
        {found.map((notice) => (
          <li key={notice}>{notices[notice].text} {notices[notice].solvedOnCard && <Link to={paths.employee(companyId, employeeId)}>Kişinin sayfasını aç</Link>}</li>
        ))}
      </ul>
    </div>
  );
}

const formatAmount = (amount: number | null) => (amount === null ? "Hesaplanamadı" : formatMoney(amount));

function Lines({ pay: { wage, monthlyHours, lines, total } }: { pay: EmployeePay }) {
  return (
    <>
      {wage && (
        <p>
          {`Aylık ücret ${formatMoney(wage.amount)} (${bases[wage.basis].toLocaleLowerCase("tr-TR")}).`}
          {monthlyHours && ` Saat ücreti, aylık ücret ${formatRate(monthlyHours)}e bölünerek bulundu (${sources[monthlyHours.source].toLocaleLowerCase("tr-TR")}).`}
          {wage.basis === "Net" && " Ücret net olduğu için tutarlar da nettir."}
        </p>
      )}
      <div className="ez-table-wrap">
        <table className="ez-table ez-table--stack">
          <thead><tr><th scope="col">Kalem</th><th scope="col">Miktar</th><th scope="col">Oran</th><th scope="col">Kaynağı</th><th scope="col">Tutar</th></tr></thead>
          <tbody>{lines.map((line) => <Line key={line.rate.item} line={line} />)}</tbody>
          <tfoot><tr><th scope="row" colSpan={4}>Toplam</th><td><strong>{formatAmount(total)}</strong></td></tr></tfoot>
        </table>
      </div>
    </>
  );
}

const Line = ({ line }: { line: PayLine }) => (
  <tr>
    <td>{payItems[line.rate.item].name}</td>
    <td data-label="Miktar">{formatQuantity(line)}</td>
    <td data-label="Oran">{formatRate(line.rate)}</td>
    <td data-label="Kaynağı">{sources[line.rate.source]}</td>
    <td data-label="Tutar">{formatAmount(line.amount)}</td>
  </tr>
);
