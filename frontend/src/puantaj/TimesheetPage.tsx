import { useState } from "react";
import { Link } from "react-router";
import { useCompanyTimesheet, type CompanyTimesheet, type Month, type TimesheetRow } from "../api/timesheets";
import { useOpenCompany } from "../firma/CompanyFrame";
import { ClosedNotice } from "../kapanis/ClosedNotice";
import { paths } from "../paths";
import { Badge } from "../ui/Badge";
import { ButtonLink } from "../ui/Button";
import { Pager } from "../ui/Pager";
import { DayMark, Legend } from "./DayMark";
import { formatCount, formatHours } from "./labels";
import { formatMonth, useMonth } from "./month";
import { MonthBar } from "./MonthBar";
import { MonthLoaded } from "./MonthLoaded";

/** Firmanın bir ayı. Herkes tam çalışmış sayılır; yalnız istisnalar kişinin sayfasından yazılır. */
export function TimesheetPage() {
  const { id: companyId } = useOpenCompany();
  const { month, setMonth } = useMonth();
  const [list, setList] = useState({ onlyUnclear: false, page: 1 });
  const timesheet = useCompanyTimesheet(companyId, month, list.onlyUnclear, list.page);

  const changeMonth = (next: Month) => {
    setList({ ...list, page: 1 });
    setMonth(next);
  };

  return (
    <>
      <div className="ez-head">
        <h1>Puantaj</h1>
        <div className="ez-head__actions">
          <MonthBar month={month} onChange={changeMonth} />
          <ButtonLink variant="secondary" to={paths.closing(companyId, month)}>Ay kapanışı</ButtonLink>
        </div>
      </div>
      <p className="ez-hint">Herkes çalışma düzenindeki kadar çalışmış sayılır. Onaylı izinler ve resmî tatiller kendiliğinden gelir; eksik günü, raporu ve mesaiyi yazmak için kişinin adına basın.</p>
      <label className="ez-check">
        <input type="checkbox" checked={list.onlyUnclear} onChange={(event) => setList({ onlyUnclear: event.target.checked, page: 1 })} />
        Yalnız belirsiz kalanlar{timesheet.data && ` (${timesheet.data.unclear})`}
      </label>
      <MonthLoaded query={timesheet}>
        {({ people, closing }) => (
          <>
            {closing && <ClosedNotice companyId={companyId} month={month} closing={closing} />}
            {people.total === 0
              ? <Nobody month={month} onlyUnclear={list.onlyUnclear} />
              : <Grid companyId={companyId} month={month} people={people} onPage={(page) => setList({ ...list, page })} />}
          </>
        )}
      </MonthLoaded>
    </>
  );
}

const Nobody = ({ month, onlyUnclear }: { month: Month; onlyUnclear: boolean }) => (
  <section className="ez-empty" role="status">
    <h2>{onlyUnclear ? "Belirsiz kalan yok" : "Bu ay çalışan personel yok"}</h2>
    <p>{onlyUnclear ? `${formatMonth(month)} puantajında açık soru kalmadı.` : "Personel eklediğinizde burada kendiliğinden görünür."}</p>
  </section>
);

type GridProps = { companyId: number; month: Month; people: CompanyTimesheet["people"]; onPage: (page: number) => void };

function Grid({ companyId, month, people: { items, total, page, pageSize }, onPage }: GridProps) {
  return (
    <>
      <div className="ez-table-wrap">
        <table className="ez-table ez-timesheet">
          <caption className="ez-sr">{formatMonth(month)} puantajı</caption>
          <thead>
            <tr>
              <th scope="col">Ad soyad</th>
              <th scope="col">Çalışılan gün</th>
              <th scope="col">Eksik gün</th>
              <th scope="col">Fazla çalışma</th>
              <th scope="col">Prim günü</th>
              {items[0]!.days.map(({ date }) => <th key={date} scope="col" className="ez-timesheet__day">{Number(date.slice(8))}</th>)}
            </tr>
          </thead>
          <tbody>{items.map((person) => <Row key={person.employeeId} companyId={companyId} month={month} person={person} />)}</tbody>
        </table>
      </div>
      <Pager page={page} pages={Math.ceil(total / pageSize)} onPage={onPage}>{total} personel</Pager>
      <Legend />
    </>
  );
}

const Row = ({ companyId, month, person: { employeeId, firstName, lastName, totals, issues, days } }: { companyId: number; month: Month; person: TimesheetRow }) => (
  <tr>
    <th scope="row">
      <Link to={paths.employeeTimesheet(companyId, employeeId, month)}>{firstName} {lastName}</Link>
      <IssueBadge issues={issues} />
    </th>
    <td>{formatCount(totals.workedDays)}</td>
    <td>{totals.missingDays}</td>
    <td>{formatHours(totals.overtimeMinutes + totals.extraHoursMinutes)} sa</td>
    <td>{formatCount(totals.premiumDays)}</td>
    {days.map((day) => <td key={day.date} className="ez-timesheet__day"><DayMark day={day} /></td>)}
  </tr>
);

function IssueBadge({ issues }: { issues: TimesheetRow["issues"] }) {
  if (issues.length === 0) return null;
  return issues.some((issue) => issue.isUnclear) ? <Badge tone="danger">Belirsiz</Badge> : <Badge tone="warning">Uyarı</Badge>;
}
