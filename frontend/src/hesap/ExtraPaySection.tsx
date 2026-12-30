import { Link } from "react-router";
import type { LeaveOwner } from "../api/leaves";
import { useEmployeePay, type PayLine, type PeriodPay } from "../api/pay";
import type { Month } from "../api/timesheets";
import { paths } from "../paths";
import { formatDate } from "../ui/dates";
import { Loaded } from "../ui/Loaded";
import { formatMoney } from "../ui/money";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { bases, formatQuantity, formatRate, notices, payItems, sources } from "./labels";

/** Puantajdaki çalışmanın aylık ücrete eklediği kazançlar: miktar, uygulanan oran, kaynağı ve tutar. */
export function ExtraPaySection({ owner, month }: { owner: LeaveOwner; month: Month }) {
  const pay = useEmployeePay(owner, month);
  return (
    <Section title="Ek kazançlar" help={<p>Bu bir bordro değildir. Aylık ücrete eklenen kazançları gösterir; vergi, prim ve kesinti içermez.</p>}>
      <Loaded query={pay}>
        {({ periods }) => (periods.length === 0
          ? <p>Bu ay ücrete eklenecek çalışma yok.</p>
          : periods.map((period) => <Period key={period.hiredOn} owner={owner} pay={period} named={periods.length > 1} />))}
      </Loaded>
    </Section>
  );
}

/** @property named Kişi ay içinde çıkıp yeniden girdiyse her dönem başlığıyla ayrılır. */
type PeriodProps = { owner: LeaveOwner; pay: PeriodPay; named: boolean };

const Period = ({ owner, pay, named }: PeriodProps) => (
  <>
    {named && <h3>{formatDate(pay.hiredOn)} girişli dönem{pay.leftOn && `, ${formatDate(pay.leftOn)} çıkışlı`}</h3>}
    <Notices owner={owner} found={pay.notices} />
    {pay.lines.length === 0 ? <p>Bu ay ücrete eklenecek çalışma yok.</p> : <Lines pay={pay} />}
  </>
);

function Notices({ owner: { companyId, employeeId }, found }: { owner: LeaveOwner; found: PeriodPay["notices"] }) {
  if (found.length === 0) return null;
  return (
    <Notice tone="warning">
      <ul>
        {found.map((notice) => {
          const { text, solvedIn } = notices[notice];
          return <li key={notice}>{text} {solvedIn && <Link className="ez-link" to={paths.employee(companyId, employeeId, solvedIn)}>Kişinin sayfasını aç</Link>}</li>;
        })}
      </ul>
    </Notice>
  );
}

const formatAmount = (amount: number | null) => (amount === null ? "Hesaplanamadı" : formatMoney(amount));

function Lines({ pay: { wage, monthlyHours, lines, total } }: { pay: PeriodPay }) {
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
