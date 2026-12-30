import { useParams } from "react-router";
import { ApiError } from "../api/client";
import { useEmployeeTimesheet, type EmployeeTimesheet, type TimesheetIssue } from "../api/timesheets";
import { useOpenCompany } from "../firma/CompanyFrame";
import { ExtraPaySection } from "../hesap/ExtraPaySection";
import { ClosedNotice } from "../kapanis/ClosedNotice";
import { parseId, paths } from "../paths";
import { Avatar } from "../ui/Avatar";
import { ButtonLink } from "../ui/Button";
import { Icon } from "../ui/Icon";
import { Message } from "../ui/Message";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { DayMark, Legend } from "./DayMark";
import { EntriesSection } from "./EntriesSection";
import { describeIssue, solvedIn } from "./labels";
import { useMonth } from "./month";
import { MonthHero } from "./MonthHero";
import { MonthLoaded } from "./MonthLoaded";
import { TotalsSection } from "./TotalsSection";

const WEEK = ["Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz"];

/** Bir personelin bir ayı: günler, toplamlar, belirsiz kalanlar ve yazılan istisnalar. */
export function EmployeeTimesheetPage() {
  const { id: companyId } = useOpenCompany();
  const { month } = useMonth();
  const employeeId = parseId(useParams().employeeId);
  const timesheet = useEmployeeTimesheet({ companyId, employeeId: employeeId ?? 0 }, month);
  const everyone = { to: paths.timesheets(companyId, month), text: "Bütün personel" };

  if (employeeId === null || (timesheet.error instanceof ApiError && timesheet.error.status === 404)) {
    return <Message title="Personel bulunamadı" actions={<ButtonLink to={everyone.to}>{everyone.text}</ButtonLink>} />;
  }

  const name = timesheet.data && `${timesheet.data.firstName} ${timesheet.data.lastName}`;
  return (
    <>
      <MonthHero companyId={companyId} month={month} page="Puantaj" person={name} back={everyone} before={name && <Avatar name={name} look="large" />} />
      <MonthLoaded query={timesheet}>
        {(person) => (
          <>
            {person.closing && <ClosedNotice companyId={companyId} month={month} closing={person.closing} />}
            {person.isLeftOut && <Notice tone="warning"><p>Bu kişi ay kapatıldıktan sonra eklendi, kapanan ayda yok. Ayın sayılarına girmesi için ay geri açılıp yeniden onaylanmalı.</p></Notice>}
            <IssueSection companyId={companyId} title="Belirsiz kalanlar" tone="danger" issues={person.issues.filter((issue) => issue.isUnclear)} />
            <IssueSection companyId={companyId} title="Uyarılar" tone="warning" issues={person.issues.filter((issue) => !issue.isUnclear)} />
            <div className="ez-cols">
              <div>
                <EntriesSection key={month} owner={{ companyId, employeeId }} month={month} person={person} />
                <Section title="Günler">
                  <Calendar days={person.days} />
                  <Legend />
                </Section>
                <ExtraPaySection owner={{ companyId, employeeId }} month={month} />
              </div>
              <div><TotalsSection totals={person.totals} /></div>
            </div>
          </>
        )}
      </MonthLoaded>
    </>
  );
}

const solutions = { workPatterns: "Çalışma düzenini aç", leaves: "İzinleri aç" };

type IssueProps = { companyId: number; title: string; tone: "danger" | "warning"; issues: TimesheetIssue[] };

function IssueSection({ companyId, title, tone, issues }: IssueProps) {
  if (issues.length === 0) return null;
  return (
    <Section title={title} count={issues.length} tone={tone} flush>
      <ul>
        {issues.map((issue) => {
          const screen = solvedIn[issue.kind];
          return (
            <li key={`${issue.kind}-${issue.date}-${issue.entryId}`} className="ez-task">
              <span className={`ez-what ez-what--${tone}`}><Icon name={tone === "danger" ? "alert" : "warning"} /></span>
              <p>{describeIssue(issue)}</p>
              {screen && <ButtonLink variant="soft" to={paths[screen](companyId)}>{solutions[screen]}</ButtonLink>}
            </li>
          );
        })}
      </ul>
    </Section>
  );
}

/** Pazartesiyle başlayan takvim. */
function Calendar({ days }: Pick<EmployeeTimesheet, "days">) {
  const offset = (new Date(`${days[0]!.date}T00:00:00Z`).getUTCDay() + 6) % 7;
  return (
    <div className="ez-calendar">
      {WEEK.map((name) => <span key={name} className="ez-calendar__name" aria-hidden="true">{name}</span>)}
      <ol>
        {days.map((day, index) => (
          <li key={day.date} style={index === 0 ? { gridColumnStart: offset + 1 } : undefined}>
            <span aria-hidden="true">{index + 1}</span>
            <DayMark day={day} />
          </li>
        ))}
      </ol>
    </div>
  );
}
