import { useState } from "react";
import { Link } from "react-router";
import { useCompanyTimesheet, type CompanyTimesheet, type Month, type TimesheetRow } from "../api/timesheets";
import { useOpenCompany } from "../firma/CompanyFrame";
import { ClosedNotice } from "../kapanis/ClosedNotice";
import { paths } from "../paths";
import { Avatar } from "../ui/Avatar";
import { Badge } from "../ui/Badge";
import { ButtonLink } from "../ui/Button";
import { Empty } from "../ui/Empty";
import { Chip } from "../ui/Hero";
import { Pager } from "../ui/Pager";
import { DayMark, Legend } from "./DayMark";
import { formatCount, formatHours } from "./labels";
import { formatMonth, useMonth } from "./month";
import { MonthHero } from "./MonthHero";
import { MonthLoaded } from "./MonthLoaded";

/** Firmanın bir ayı. Herkes tam çalışmış sayılır; yalnız istisnalar kişinin sayfasından yazılır. */
export function TimesheetPage() {
  const { id: companyId } = useOpenCompany();
  const { month } = useMonth();
  const [onlyUnclear, setOnlyUnclear] = useState(false);
  // Sayfa numarası ayıyla durur: başka aya geçince liste baştan başlar.
  const [turned, setTurned] = useState({ month, page: 1 });
  const page = turned.month === month ? turned.page : 1;
  const timesheet = useCompanyTimesheet(companyId, month, onlyUnclear, page);
  const filter = (isChecked: boolean) => {
    setOnlyUnclear(isChecked);
    setTurned({ month, page: 1 });
  };

  return (
    <>
      <MonthHero
        companyId={companyId}
        month={month}
        page="Puantaj"
        chips={timesheet.data && <UnclearChip count={timesheet.data.unclear} />}
        help={<p>Herkes çalışma düzenindeki kadar çalışmış sayılır; onaylı izinler ve resmî tatiller kendiliğinden gelir. Eksik günü, raporu ve mesaiyi kişinin adına basıp yazın.</p>}
        actions={<ButtonLink variant="moon" size="lg" icon="moon" to={paths.closing(companyId, month)}>Ay kapanışı</ButtonLink>}
      />
      <label className="ez-check">
        <input type="checkbox" checked={onlyUnclear} onChange={(event) => filter(event.target.checked)} />
        Yalnız belirsiz kalanlar{timesheet.data && ` (${timesheet.data.unclear})`}
      </label>
      <MonthLoaded query={timesheet}>
        {({ people, closing }) => (
          <>
            {closing && <ClosedNotice companyId={companyId} month={month} closing={closing} />}
            {people.total === 0
              ? <Nobody month={month} onlyUnclear={onlyUnclear} />
              : <Grid companyId={companyId} month={month} people={people} onPage={(next) => setTurned({ month, page: next })} />}
          </>
        )}
      </MonthLoaded>
    </>
  );
}

const UnclearChip = ({ count }: { count: number }) =>
  count === 0 ? <Chip icon="check">Belirsiz kalan yok</Chip> : <Chip icon="warning">{count} kişide belirsizlik</Chip>;

const Nobody = ({ month, onlyUnclear }: { month: Month; onlyUnclear: boolean }) => (
  <div role="status">
    <Empty title={onlyUnclear ? "Belirsiz kalan yok" : "Bu ay çalışan personel yok"}>
      <p>{onlyUnclear ? `${formatMonth(month)} puantajında açık soru kalmadı.` : "Personel eklediğinizde burada kendiliğinden görünür."}</p>
    </Empty>
  </div>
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

function Row({ companyId, month, person: { employeeId, firstName, lastName, totals, issues, days } }: { companyId: number; month: Month; person: TimesheetRow }) {
  const name = `${firstName} ${lastName}`;
  return (
    <tr>
      <th scope="row">
        <div className="ez-who">
          <Avatar name={name} look="small" />
          <div>
            <Link to={paths.employeeTimesheet(companyId, employeeId, month)}>{name}</Link>
            <IssueBadge issues={issues} />
          </div>
        </div>
      </th>
      <td>{formatCount(totals.workedDays)}</td>
      <td>{totals.missingDays}</td>
      <td>{formatHours(totals.overtimeMinutes + totals.extraHoursMinutes)} sa</td>
      <td>{formatCount(totals.premiumDays)}</td>
      {days.map((day) => <td key={day.date} className="ez-timesheet__day"><DayMark day={day} /></td>)}
    </tr>
  );
}

function IssueBadge({ issues }: { issues: TimesheetRow["issues"] }) {
  if (issues.length === 0) return null;
  return issues.some((issue) => issue.isUnclear) ? <Badge tone="danger">Belirsiz</Badge> : <Badge tone="warning">Uyarı</Badge>;
}
