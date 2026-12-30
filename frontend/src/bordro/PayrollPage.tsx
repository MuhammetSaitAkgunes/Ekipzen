import { Link } from "react-router";
import { usePayrollMonth, type PayrollMonth, type PayrollPerson, type PayrollApproval } from "../api/payroll";
import type { Month } from "../api/timesheets";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { addMonths, formatMonth, useMonth } from "../puantaj/month";
import { MonthLoaded } from "../puantaj/MonthLoaded";
import { Avatar } from "../ui/Avatar";
import { Badge } from "../ui/Badge";
import { Button, ButtonLink } from "../ui/Button";
import { formatDate, formatMoment, today } from "../ui/dates";
import { Empty } from "../ui/Empty";
import { FormError } from "../ui/form";
import { Chip } from "../ui/Hero";
import { Log, type LogEntry } from "../ui/Log";
import { formatMoney } from "../ui/money";
import { Notice } from "../ui/Notice";
import { Ring } from "../ui/Ring";
import { Section } from "../ui/Section";
import { ExternalFileSection } from "./ExternalFileSection";
import { comparisons, notices, stateIcons, states, warnings } from "./labels";
import { ApproveDialog, WithdrawDialog } from "./PayrollDialogs";
import { PayrollHero } from "./PayrollHero";
import { PayrollSettingsSection } from "./PayrollSettingsSection";
import { usePayrollSteps, type PayrollSteps } from "./usePayrollSteps";

/** Kapanmış ayın bordrosu. İlk açılışta biten son ay görünür. */
export function PayrollPage() {
  const { id: companyId } = useOpenCompany();
  const { month } = useMonth(addMonths(today().slice(0, 7), -1));
  return <OpenMonth key={month} companyId={companyId} month={month} />;
}

const notRead = { fingerprint: null, history: [] };

function OpenMonth({ companyId, month }: { companyId: number; month: Month }) {
  const payroll = usePayrollMonth(companyId, month);
  const steps = usePayrollSteps(companyId, month, payroll.data ?? notRead);
  return (
    <>
      <PayrollHero
        companyId={companyId}
        month={month}
        chips={payroll.data && <Chip icon={stateIcons[payroll.data.state]}>{states[payroll.data.state].name}</Chip>}
        aside={payroll.data && payroll.data.people.length > 0 && <MatchRing people={payroll.data.people} />}
        actions={payroll.data && <Actions companyId={companyId} month={month} payroll={payroll.data} steps={steps} />}
      />
      {steps.message && <Notice role="status"><p>{steps.message}</p></Notice>}
      <FormError error={steps.conflict} />
      <MonthLoaded query={payroll}>{(data) => <Payroll companyId={companyId} month={month} payroll={data} />}</MonthLoaded>
      <PayrollSettingsSection companyId={companyId} month={month} />
      {payroll.data && steps.approve && <ApproveDialog month={month} payroll={payroll.data} approve={steps.approve} onLeave={steps.leave} />}
      {steps.withdraw && <WithdrawDialog month={month} withdraw={steps.withdraw} onLeave={steps.leave} />}
    </>
  );
}

function MatchRing({ people }: { people: PayrollPerson[] }) {
  const matching = people.filter(({ comparison }) => comparison === "Matches").length;
  return (
    <div className="ez-stat">
      <Ring share={matching / people.length} size={108} width={12}><span className="ez-ring__no">{matching}/{people.length}</span></Ring>
      <span>müşavirle tutuyor</span>
    </div>
  );
}

type Props = { companyId: number; month: Month; payroll: PayrollMonth };

/** Onaylayan ve onayını geri alan yalnız müşavirdir. */
function Actions({ companyId, month, payroll: { state }, steps: { askToApprove, askToWithdraw } }: Props & { steps: PayrollSteps }) {
  const isAdvisor = useOpenCompany().role === "Advisor";
  if (state === "MonthOpen") return <ButtonLink variant="moon" size="lg" icon="moon" to={paths.closing(companyId, month)}>Ay kapanışını aç</ButtonLink>;
  if (!isAdvisor) return <p>Bordroyu yalnız mali müşavir onaylayabilir.</p>;
  if (state === "Approved") return <Button variant="night" icon="undo" onClick={askToWithdraw}>Onayı geri al</Button>;
  return (
    <>
      <Button variant="moon" size="lg" icon="check" disabled={!askToApprove} onClick={askToApprove}>Bordroyu onayla</Button>
      {!askToApprove && <p>Hesaplanabilen kimse yok.</p>}
    </>
  );
}

const outdated = "Bazı kişilerin vergi matrahı ya da icra toplamı önceki ayların bugünkü haline uymuyor; kim oldukları listede yazıyor.";
/** Düzeltme en eski aydan başlar: her ay bir öncekine dayanır. */
const outdatedBases = {
  MonthOpen: null,
  Draft: `${outdated} Önceki aylardan aynı uyarıyı verenlerin onayını en eskisinden başlayarak geri alıp yeniden onaylayın; bu ay kendiliğinden yeniden hesaplanır.`,
  Approved: `${outdated} Önceki aylardan onayı düşeni ve aynı uyarıyı vereni en eskisinden başlayarak yeniden onaylayın, sonra bu ayın onayını geri alıp yeniden onaylayın.`,
};

function Payroll({ companyId, month, payroll }: Props) {
  if (payroll.state === "MonthOpen") {
    return (
      <>
        <div role="status">
          <Empty title={`${formatMonth(month)} kapalı değil`}><p>Bordro yalnız kapanan aydan hesaplanır.</p></Empty>
        </div>
        <History records={payroll.history} />
      </>
    );
  }
  return (
    <>
      {payroll.unsupportedMonth && <Notice tone="danger" role="alert"><p>{payroll.unsupportedMonth}</p></Notice>}
      {payroll.hasLostBasis && <Notice tone="warning" role="status"><p>{outdatedBases[payroll.state]}</p></Notice>}
      <People companyId={companyId} month={month} people={payroll.people} />
      {payroll.state === "Draft" && !payroll.unsupportedMonth && <ExternalFileSection companyId={companyId} month={month} />}
      <History records={payroll.history} />
    </>
  );
}

const People = ({ companyId, month, people }: { companyId: number; month: Month; people: PayrollPerson[] }) => (
  <div className="ez-table-wrap">
    <table className="ez-table ez-table--stack ez-table--top">
      <caption className="ez-sr">{formatMonth(month)} bordrosu</caption>
      <thead><tr><th scope="col">Ad soyad</th><th scope="col" className="ez-amount">Brüt</th><th scope="col" className="ez-amount">Net</th><th scope="col" className="ez-amount">Net ödenen</th><th scope="col">Müşavirin programıyla</th></tr></thead>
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
  const fullName = `${person.firstName} ${person.lastName}`;
  const texts = [...person.refusals, ...person.notices.map((notice) => notices[notice]), ...person.warnings.map((warning) => warnings[warning])];
  return (
    <tr>
      <td>
        <div className="ez-who">
          <Avatar name={fullName} look="small" />
          <div>
            <Link to={to}>{fullName}</Link>
            {isRepeated && <p className="ez-meta">{formatDate(person.hiredOn)} girişli dönem</p>}
            {texts.map((text) => <p key={text} className="ez-meta">{text}</p>)}
          </div>
        </div>
      </td>
      <td data-label="Brüt" className="ez-amount">{money(person.grossPay)}</td>
      <td data-label="Net" className="ez-amount">{money(person.netPay)}</td>
      <td data-label="Net ödenen" className="ez-amount">{money(person.amountPayable)}</td>
      <td><Badge tone={tone}>{person.differences > 0 ? `${person.differences} kalemde fark var` : name}</Badge></td>
    </tr>
  );
}

/** Her onay, geri alındıysa üstünde geri alınışıyla. */
const entriesOf = ({ id, approvedAtUtc, approvedBy, isInForce, withdrawal }: PayrollApproval): LogEntry[] => [
  ...(withdrawal ? [{ key: `${id}-geri`, icon: "undo" as const, title: `${withdrawal.by} onayını geri aldı`, detail: formatMoment(withdrawal.atUtc), quote: withdrawal.reason }] : []),
  {
    key: `${id}`, icon: "check", isInForce, title: `${approvedBy} onayladı`,
    detail: `${formatMoment(approvedAtUtc)}${withdrawal || isInForce ? "" : " · ay geri açıldığı için geçersiz"}`,
  },
];

const History = ({ records }: { records: PayrollMonth["history"] }) =>
  records.length === 0 ? null : <Section title="Onay geçmişi" flush><Log entries={records.flatMap(entriesOf)} /></Section>;
