import { Link } from "react-router";
import { usePayrollMonth, type PayrollMonth, type PayrollPerson } from "../api/payroll";
import type { Month } from "../api/timesheets";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { addMonths, formatMonth, useMonth } from "../puantaj/month";
import { MonthBar } from "../puantaj/MonthBar";
import { MonthLoaded } from "../puantaj/MonthLoaded";
import { Badge } from "../ui/Badge";
import { ButtonLink } from "../ui/Button";
import { formatDate, formatMoment, today } from "../ui/dates";
import { formatMoney } from "../ui/money";
import { Section } from "../ui/Section";
import { ExternalFileSection } from "./ExternalFileSection";
import { comparisons, notices, warnings } from "./labels";
import { PayrollApprovalSection } from "./PayrollApprovalSection";
import { PayrollSettingsSection } from "./PayrollSettingsSection";

/** Kapanmış ayın bordrosu. İlk açılışta biten son ay görünür. */
export function PayrollPage() {
  const { id: companyId } = useOpenCompany();
  const { month, setMonth } = useMonth(addMonths(today().slice(0, 7), -1));
  const payroll = usePayrollMonth(companyId, month);
  return (
    <>
      <div className="ez-head">
        <h1>Bordro</h1>
        <div className="ez-head__actions">
          <MonthBar month={month} onChange={setMonth} />
          <ButtonLink variant="secondary" to={paths.closing(companyId, month)}>Ay kapanışını aç</ButtonLink>
        </div>
      </div>
      <ControlMode />
      <MonthLoaded query={payroll}>{(data) => <Payroll key={month} companyId={companyId} month={month} payroll={data} />}</MonthLoaded>
      <PayrollSettingsSection companyId={companyId} month={month} />
    </>
  );
}

/** Ekipzen'in hesabı bildirilmez; kimse bunu resmî bordro sanmamalı. */
export const ControlMode = () => (
  <p className="ez-form-warning" role="note">
    Kontrol amaçlıdır, resmî bordro değildir. Resmî bordro müşavirin kendi programında hazırlanır ve oradan bildirilir; Ekipzen aynı ayı kapanan puantajdan hesaplayıp ikisini karşılaştırır.
  </p>
);

const outdated = "Bazı kişilerin vergi matrahı ya da icra toplamı önceki ayların bugünkü haline uymuyor; kim oldukları listede yazıyor.";
/** Düzeltme en eski aydan başlar: her ay bir öncekine dayanır. */
const outdatedBases = {
  MonthOpen: null,
  Draft: `${outdated} Önceki aylardan aynı uyarıyı verenlerin onayını en eskisinden başlayarak geri alıp yeniden onaylayın; bu ay kendiliğinden yeniden hesaplanır.`,
  Approved: `${outdated} Önceki aylardan onayı düşeni ve aynı uyarıyı vereni en eskisinden başlayarak yeniden onaylayın, sonra bu ayın onayını geri alıp yeniden onaylayın.`,
};

type Props = { companyId: number; month: Month; payroll: PayrollMonth };

function Payroll({ companyId, month, payroll }: Props) {
  if (payroll.state === "MonthOpen") {
    return (
      <>
        <section className="ez-empty" role="status">
          <h2>{formatMonth(month)} kapalı değil</h2>
          <p>Bordro yalnız kapanan aydan hesaplanır. Ay kapanınca burada kendiliğinden görünür.</p>
        </section>
        <History records={payroll.history} />
      </>
    );
  }
  return (
    <>
      {payroll.unsupportedMonth && <p className="ez-form-error" role="alert">{payroll.unsupportedMonth}</p>}
      {payroll.hasLostBasis && <p className="ez-form-warning" role="status">{outdatedBases[payroll.state]}</p>}
      <People companyId={companyId} month={month} people={payroll.people} />
      <PayrollApprovalSection companyId={companyId} month={month} payroll={payroll} />
      {payroll.state === "Draft" && !payroll.unsupportedMonth && <ExternalFileSection companyId={companyId} month={month} />}
      <History records={payroll.history} />
    </>
  );
}

const People = ({ companyId, month, people }: { companyId: number; month: Month; people: PayrollPerson[] }) => (
  <div className="ez-table-wrap">
    <table className="ez-table ez-table--stack ez-table--top">
      <caption className="ez-sr">{formatMonth(month)} bordrosu</caption>
      <thead><tr><th scope="col">Ad soyad</th><th scope="col">Brüt</th><th scope="col">Net</th><th scope="col">Net ödenen</th><th scope="col">Müşavirin programıyla</th></tr></thead>
      <tbody>
        {people.map((person) => <Person key={`${person.employeeId}-${person.hiredOn}`} to={paths.payrollPerson(companyId, person.employeeId, month)} person={person} isRepeated={people.filter(({ employeeId }) => employeeId === person.employeeId).length > 1} />)}
      </tbody>
    </table>
  </div>
);

const money = (amount: number | null) => (amount === null ? "Yok" : formatMoney(amount));

/** @param isRepeated Kişinin o ay iki dönemi var; satırlar giriş günüyle ayrılır. */
function Person({ to, person, isRepeated }: { to: string; person: PayrollPerson; isRepeated: boolean }) {
  const { name, tone } = comparisons[person.comparison];
  const texts = [...person.refusals, ...person.notices.map((notice) => notices[notice]), ...person.warnings.map((warning) => warnings[warning])];
  return (
    <tr>
      <td>
        <Link to={to}>{person.firstName} {person.lastName}</Link>
        {isRepeated && <span className="ez-hint">{formatDate(person.hiredOn)} girişli dönem</span>}
        {texts.map((text) => <p key={text} className="ez-hint">{text}</p>)}
      </td>
      <td data-label="Brüt" className="ez-amount">{money(person.grossPay)}</td>
      <td data-label="Net" className="ez-amount">{money(person.netPay)}</td>
      <td data-label="Net ödenen" className="ez-amount">{money(person.amountPayable)}</td>
      <td><Badge tone={tone}>{person.differences > 0 ? `${person.differences} kalemde fark var` : name}</Badge></td>
    </tr>
  );
}

function History({ records }: { records: PayrollMonth["history"] }) {
  if (records.length === 0) return null;
  return (
    <Section title="Onay geçmişi">
      <ul className="ez-files">
        {records.map(({ id, approvedAtUtc, approvedBy, isInForce, withdrawal }) => (
          <li key={id}>
            <p>{formatMoment(approvedAtUtc)}: {approvedBy} onayladı.</p>
            {withdrawal && <p>{formatMoment(withdrawal.atUtc)}: {withdrawal.by} onayını geri aldı. Gerekçe: {withdrawal.reason}</p>}
            {!withdrawal && !isInForce && <p>Ay geri açıldığı için bu onay geçersiz.</p>}
          </li>
        ))}
      </ul>
    </Section>
  );
}
