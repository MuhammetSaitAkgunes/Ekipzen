import type { ReactNode } from "react";
import type { ClosingRecord, MonthClosing } from "../api/closings";
import type { Month } from "../api/timesheets";
import { formatMonth } from "../puantaj/month";
import { monthStates, YearBar } from "../puantaj/YearBar";
import { formatMoment } from "../ui/dates";
import { Help } from "../ui/Disclosure";
import { Chip } from "../ui/Hero";
import { Icon, type IconName } from "../ui/Icon";
import { describeJob, jobOf } from "./labels";
import { PeopleRing } from "./PeopleRing";
import { summarize } from "./summary";

type Props = { companyId: number; month: Month; closing: MonthClosing; actions: ReactNode };

const stateIcons: Record<MonthClosing["state"], IconName> = { NotFinished: "clock", Open: "edit", Reopened: "undo", Closed: "lock" };

/** Soldan sağa: hangi ay, kaç kişi hazır, kapatmayı ne durduruyor, neye basılacak. Altta yılın ayları. */
export function ClosingHero({ companyId, month, closing, actions }: Props) {
  const { state, people } = closing;
  const { ready, wholeMonth, isReady, mark } = summarize(closing);
  return (
    <div className="ez-hero ez-month">
      <div className="ez-month__body">
        <div className="ez-month__name">
          <div className="ez-month__top">
            <p aria-hidden="true">Ay kapanışı</p>
            <Help about="ay kapanışı"><p>Biten ayın sayıları burada onaylanıp kapatılır. Bordro ve dosyalar kapanan aydan hazırlanır.</p></Help>
          </div>
          <h1><span className="ez-sr">Ay kapanışı, </span>{formatMonth(month)}</h1>
          <div className="ez-chips">
            {!(isReady && state === "Open") && <Chip icon={stateIcons[state]}>{monthStates[state]}</Chip>}
            {isReady && <Chip icon="check">{monthStates.Ready}</Chip>}
          </div>
        </div>
        <div>
          {wholeMonth
            ? <p className="ez-month__job"><Icon name={jobOf(wholeMonth).icon} size={44} />{describeJob(wholeMonth)}</p>
            : <PeopleRing ready={ready} total={people} />}
        </div>
        <Why closing={closing} />
        <div className="ez-month__act">{actions}</div>
      </div>
      <YearBar companyId={companyId} month={month} current={mark} />
    </div>
  );
}

type LineProps = { icon: IconName; isBlocking?: boolean; children: ReactNode };
const Line = ({ icon, isBlocking, children }: LineProps) => <li className={isBlocking ? "is-no" : undefined}><Icon name={icon} /><span>{children}</span></li>;

function Why({ closing }: { closing: MonthClosing }) {
  const { state, people, history: [last] } = closing;
  if (state === "Closed" && last) return <Frozen people={people} last={last} />;

  const { tallies, warnings, wholeMonth } = summarize(closing);
  // Bütün ayın engeli ortada zaten yazıyor.
  if (wholeMonth && tallies.length === 0) return null;
  return (
    <div className="ez-month__why">
      <h2>{tallies.length === 0 ? "Kapatmayı durduran iş yok" : "Kapatmayı durduran işler"}</h2>
      <ul>
        {tallies.map(({ icon, text }) => <Line key={text} icon={icon} isBlocking>{text}</Line>)}
        {tallies.length === 0 && warnings.length > 0 && <Line icon="warning">{warnings.length} uyarı var</Line>}
        {state === "Reopened" && <Line icon="undo">Firmanın onayı düştü, ay yeniden kapatılmalı</Line>}
      </ul>
    </div>
  );
}

const Frozen = ({ people, last }: { people: number; last: ClosingRecord }) => (
  <div className="ez-month__why">
    <h2>{people} kişinin sayıları donduruldu</h2>
    <ul>
      <Line icon="person">{last.closedBy} kapattı</Line>
      <Line icon="clock">{formatMoment(last.closedAtUtc)}</Line>
    </ul>
  </div>
);
