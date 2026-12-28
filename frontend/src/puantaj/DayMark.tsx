import type { DayKind, TimesheetDay } from "../api/timesheets";
import { dayKinds, describeDay, formatHours } from "./labels";

/** Günün işareti; ekran okuyucu işareti değil anlamını okur. */
export const DayMark = ({ day }: { day: TimesheetDay }) => (
  <span className={`ez-day ez-day--${day.kind}`} title={describeDay(day)}>
    <span aria-hidden="true">
      {dayKinds[day.kind].mark}
      {day.workedMinutes > 0 && <small>+{formatHours(day.workedMinutes)}</small>}
    </span>
    <span className="ez-sr">{describeDay(day)}</span>
  </span>
);

const shown: DayKind[] = ["Work", "HalfHoliday", "Holiday", "WeeklyRest", "AnnualLeave", "Missing", "Unknown"];
const names: Partial<Record<DayKind, string>> = { WeeklyRest: "Hafta tatili ya da çalışılmayan gün", AnnualLeave: "Ücretli izin", Missing: "Eksik gün (rapor ve ücretsiz izin dahil)" };

export const Legend = () => (
  <ul className="ez-legend" aria-label="İşaretler">
    {shown.map((kind) => (
      <li key={kind}><span className={`ez-day ez-day--${kind}`} aria-hidden="true">{dayKinds[kind].mark}</span>{names[kind] ?? dayKinds[kind].text}</li>
    ))}
    <li><span className="ez-day" aria-hidden="true"><small>+2</small></span>O gün yazılan ek çalışma, saat</li>
  </ul>
);
