import { Link } from "react-router";
import type { PayrollMonth, PayrollPerson } from "../api/payroll";
import type { Month } from "../api/timesheets";
import { paths } from "../paths";
import { formatMonth } from "../puantaj/month";
import { Avatar } from "../ui/Avatar";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { formatMoney } from "../ui/money";
import { Notice } from "../ui/Notice";
import { Ring } from "../ui/Ring";
import { comparisons, notices, warnings } from "./labels";

const isCalculated = ({ grossPay }: PayrollPerson) => grossPay !== null;

/** Müşavirin tutarları girilmeden "tutuyor" denmez; o zamana kadar kaç kişinin hesaplandığı sayılır. */
export function Progress({ people }: { people: PayrollPerson[] }) {
  const matching = people.filter(({ comparison }) => comparison === "Matches").length;
  const isCompared = matching > 0 || people.some(({ comparison }) => comparison === "Differs");
  const done = isCompared ? matching : people.filter(isCalculated).length;
  return (
    <div className="ez-stat">
      <Ring share={done / people.length} size={108} width={12}><span className="ez-ring__no">{done}/{people.length}</span></Ring>
      <span>{isCompared ? "müşavirle tutuyor" : "hesaplandı"}</span>
    </div>
  );
}

/** Hesaplanamayanların hepsinde aynı olan nedenler. Tek kişide ortak neden aranmaz. */
const findShared = (people: PayrollPerson[]) => {
  const [first, ...others] = people.filter((person) => !isCalculated(person));
  if (!first || others.length === 0) return [];
  return first.refusals.filter((text) => others.every(({ refusals }) => refusals.includes(text)));
};

/** Hesabı durduran ortak neden bir kez, listenin üstünde yazar. */
export function RefusalNotice({ payroll: { people, settings, unsupportedMonth }, onOpenSettings }: { payroll: PayrollMonth; onOpenSettings: () => void }) {
  const count = people.filter((person) => !isCalculated(person)).length;
  const lacksSettings = settings === null && count > 0;
  const shared = findShared(people);
  const texts = shared.length === 0 && lacksSettings ? ["Firmanın bordro ayarları seçilmemiş."] : shared;
  if (unsupportedMonth || texts.length === 0) return null;
  return (
    <Notice tone="warning" actions={lacksSettings && <Button variant="soft" icon="tune" onClick={onOpenSettings}>Bordro ayarlarını aç</Button>}>
      <p><strong>{count} kişi hesaplanamadı</strong></p>
      {texts.map((text) => <p key={text}>{text}</p>)}
    </Notice>
  );
}

export function PeopleTable({ companyId, month, people }: { companyId: number; month: Month; people: PayrollPerson[] }) {
  const shared = findShared(people);
  return (
    <div className="ez-table-wrap">
      <table className="ez-table ez-table--stack ez-table--top">
        <caption className="ez-sr">{formatMonth(month)} bordrosu</caption>
        <thead><tr><th scope="col">Ad soyad</th><th scope="col" className="ez-amount">Brüt</th><th scope="col" className="ez-amount">Net</th><th scope="col" className="ez-amount">Net ödenen</th><th scope="col">Müşavirin programıyla</th></tr></thead>
        <tbody>
          {people.map((person) => (
            <Person
              key={`${person.employeeId}-${person.hiredOn}`}
              to={paths.payrollPerson(companyId, person.employeeId, month)}
              person={{ ...person, refusals: person.refusals.filter((text) => !shared.includes(text)) }}
              isRepeated={people.filter(({ employeeId }) => employeeId === person.employeeId).length > 1}
            />
          ))}
        </tbody>
      </table>
    </div>
  );
}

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
