import type { ReactNode } from "react";
import { Link } from "react-router";
import { useYearClosings, type MonthState } from "../api/closings";
import type { Month } from "../api/timesheets";
import { ButtonLink } from "../ui/Button";
import { addMonths, formatMonth, monthsOf } from "./month";

/** `Ready`: firmanın açık ayında engel kalmadı; yalnız kapanış ekranı bilir. */
export type MonthMarkState = MonthState | "Ready";

export const monthStates: Record<MonthMarkState, string> = {
  NotFinished: "Ay bitmedi",
  Open: "Açık",
  Reopened: "Geri açıldı",
  Ready: "Kapatılmaya hazır",
  Closed: "Kapalı",
};

const ringed = (inner: number) => <><circle className="ez-mk__box" cx="12" cy="12" r="8.5" /><circle className="ez-mk__in" cx="12" cy="12" r={inner} /></>;

const marks: Record<MonthMarkState, ReactNode> = {
  NotFinished: <circle className="ez-mk__wait" cx="12" cy="12" r="5" />,
  Open: ringed(2.5),
  Reopened: ringed(2.5),
  Ready: ringed(5),
  Closed: <><circle className="ez-mk__on" cx="12" cy="12" r="9" /><path className="ez-mk__tick" d="M8.2 12.4l2.7 2.7 4.9-5.4" /></>,
};

type Props = { companyId: number; month: Month; current?: MonthMarkState };

/** Yılın ayları ve her birinin kapanış durumu; unutulan ay bir bakışta görülür. Durumlar okunamazsa aylar yine açılır. */
export function YearBar({ companyId, month, current }: Props) {
  const year = month.slice(0, 4);
  const closings = useYearClosings(companyId, year).data;
  return (
    <nav className="ez-year" aria-label="Ay">
      <p className="ez-sr" role="status">{formatMonth(month)}</p>
      <div className="ez-year__pick">
        <YearLink label="Önceki yıl" icon="left" month={addMonths(month, -12)} />
        <strong>{year}</strong>
        <YearLink label="Sonraki yıl" icon="right" month={addMonths(month, 12)} />
      </div>
      <ol>
        {monthsOf(year).map((listed, index) => (
          <MonthLink key={listed} month={listed} isCurrent={listed === month} state={(listed === month && current) || closings?.[index]?.state} />
        ))}
      </ol>
    </nav>
  );
}

const linkTo = (month: Month) => ({ to: { search: `?ay=${month}` }, replace: true });

const YearLink = ({ label, icon, month }: { label: string; icon: "left" | "right"; month: Month }) => (
  <ButtonLink variant="night" icon={icon} aria-label={`${label}: ${month.slice(0, 4)}`} {...linkTo(month)} />
);

function MonthLink({ month, isCurrent, state }: { month: Month; isCurrent: boolean; state: MonthMarkState | undefined }) {
  const name = state ? `${formatMonth(month)}, ${monthStates[state]}` : formatMonth(month);
  return (
    <li className={state && state !== "NotFinished" ? undefined : "is-wait"}>
      <Link {...linkTo(month)} aria-current={isCurrent ? "true" : undefined} aria-label={name} title={name}>
        <svg className="ez-mk" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true">{marks[state ?? "NotFinished"]}</svg>
        {formatMonth(month).slice(0, 3)}
      </Link>
    </li>
  );
}
