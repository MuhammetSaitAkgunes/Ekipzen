import { Link, useParams } from "react-router";
import { ApiError } from "../api/client";
import { useEmployeeTimesheet, type EmployeeTimesheet, type TimesheetTotals } from "../api/timesheets";
import { useOpenCompany } from "../firma/CompanyFrame";
import { ExtraPaySection } from "../hesap/ExtraPaySection";
import { ClosedNotice } from "../kapanis/ClosedNotice";
import { parseId, paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { Message } from "../ui/Message";
import { Section } from "../ui/Section";
import { DayMark, Legend } from "./DayMark";
import { EntriesSection } from "./EntriesSection";
import { describeIssue, formatCount, formatHours, solvedIn } from "./labels";
import { useMonth } from "./month";
import { MonthBar } from "./MonthBar";
import { MonthLoaded } from "./MonthLoaded";

const WEEK = ["Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz"];

/** Bir personelin bir ayı: günler, toplamlar, belirsiz kalanlar ve yazılan istisnalar. */
export function EmployeeTimesheetPage() {
  const { id: companyId } = useOpenCompany();
  const { month, setMonth } = useMonth();
  const employeeId = parseId(useParams().employeeId);
  const timesheet = useEmployeeTimesheet({ companyId, employeeId: employeeId ?? 0 }, month);
  const back = <ButtonLink variant="secondary" to={paths.timesheets(companyId, month)}>Bütün personel</ButtonLink>;

  if (employeeId === null || (timesheet.error instanceof ApiError && timesheet.error.status === 404)) {
    return <Message title="Personel bulunamadı" actions={back} />;
  }

  const name = timesheet.data && `${timesheet.data.firstName} ${timesheet.data.lastName}`;
  return (
    <>
      <div className="ez-head">
        <h1>{name ?? "Puantaj"}</h1>
        <div className="ez-head__actions">
          <MonthBar month={month} onChange={setMonth} />
          {back}
        </div>
      </div>
      <MonthLoaded query={timesheet}>
        {(person) => (
          <>
            {person.closing && <ClosedNotice companyId={companyId} month={month} closing={person.closing} />}
            {person.isLeftOut && <p className="ez-form-warning">Bu kişi ay kapatıldıktan sonra eklendi, kapanan ayda yok. Ayın sayılarına girmesi için ay geri açılıp yeniden onaylanmalı.</p>}
            <Issues companyId={companyId} issues={person.issues} />
            <EntriesSection key={month} owner={{ companyId, employeeId }} month={month} person={person} />
            <Section title="Günler">
              <Calendar days={person.days} />
              <Legend />
            </Section>
            <Section title="Ay toplamı"><Totals totals={person.totals} /></Section>
            <ExtraPaySection owner={{ companyId, employeeId }} month={month} />
          </>
        )}
      </MonthLoaded>
    </>
  );
}

const solutions = { workPatterns: "Çalışma düzenini aç", leaves: "İzinleri aç" };

function Issues({ companyId, issues }: Pick<EmployeeTimesheet, "issues"> & { companyId: number }) {
  const groups = [
    { title: "Belirsiz kalanlar", look: "ez-form-error", items: issues.filter((issue) => issue.isUnclear) },
    { title: "Uyarılar", look: "ez-form-warning", items: issues.filter((issue) => !issue.isUnclear) },
  ];
  return groups.filter(({ items }) => items.length > 0).map(({ title, look, items }) => (
    <section key={title} className={look} aria-label={title}>
      <h2>{title}</h2>
      <ul>
        {items.map((issue) => {
          const screen = solvedIn[issue.kind];
          return (
            <li key={`${issue.kind}-${issue.date}-${issue.entryId}`}>
              {describeIssue(issue)} {screen && <Link to={paths[screen](companyId)}>{solutions[screen]}</Link>}
            </li>
          );
        })}
      </ul>
    </section>
  ));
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

const withDays = (days: number, minutes: number) => (days > 0 ? `${days} gün, ${formatHours(minutes)} saat` : "Yok");

function Totals({ totals }: { totals: TimesheetTotals }) {
  const rows = [
    ["Prim günü", formatCount(totals.premiumDays)],
    ["Çalışılan gün", formatCount(totals.workedDays)],
    ["Yemek günü", `${formatCount(totals.mealDays)}${totals.mealDaysEntered ? "" : " (çalışılan gün)"}`],
    ["Hafta tatili", totals.weeklyRestDays],
    ["Çalışılmayan gün", totals.offDays],
    ["Resmî tatil", totals.holidayDays],
    ["Yıllık izin", totals.annualLeaveDays],
    ["Öteki ücretli izin", totals.otherPaidLeaveDays],
    ["Eksik gün", totals.missingByReason.map(({ reason, days }) => `${days} ${reason?.name ?? "nedeni okunamıyor"}`).join(", ") || "Yok"],
    ["Fazla çalışma", `${formatHours(totals.overtimeMinutes)} saat`],
    ["Fazla süreli çalışma", `${formatHours(totals.extraHoursMinutes)} saat`],
    ["Hafta tatilinde çalışma", withDays(totals.restDayWorkDays, totals.restDayWorkMinutes)],
    ["Resmî tatilde çalışma", withDays(totals.holidayWorkDays, totals.holidayWorkMinutes)],
  ] as const;
  return <dl className="ez-grid">{rows.map(([label, value]) => <div key={label}><dt>{label}</dt><dd>{value}</dd></div>)}</dl>;
}
