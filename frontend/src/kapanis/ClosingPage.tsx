import { Link } from "react-router";
import { useMonthClosing, useYearClosings, type ClosingItem, type ClosingPerson, type MonthClosing } from "../api/closings";
import { roleLabels } from "../api/companies";
import type { Month } from "../api/timesheets";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { addMonths, formatMonth, useMonth } from "../puantaj/month";
import { MonthBar } from "../puantaj/MonthBar";
import { MonthLoaded } from "../puantaj/MonthLoaded";
import { Badge } from "../ui/Badge";
import { ButtonLink } from "../ui/Button";
import { formatDate, formatMoment, today } from "../ui/dates";
import { Section } from "../ui/Section";
import { ApprovalSection } from "./ApprovalSection";
import { describeItem, laterChanges, states } from "./labels";

/** Bir ayın kapanışı: engelleyenler, uyarılar, firmanın onayı, geri açma ve geçmiş. İlk açılışta biten son ay görünür. */
export function ClosingPage() {
  const { id: companyId } = useOpenCompany();
  const { month, setMonth } = useMonth(addMonths(today().slice(0, 7), -1));
  const closing = useMonthClosing(companyId, month);
  return (
    <>
      <div className="ez-head">
        <h1>Ay kapanışı</h1>
        <div className="ez-head__actions">
          <MonthBar month={month} onChange={setMonth} />
          <ButtonLink variant="secondary" to={paths.timesheets(companyId, month)}>Puantajı aç</ButtonLink>
        </div>
      </div>
      <p className="ez-hint">Biten ayın sayıları burada onaylanıp kapatılır. Kapanan ay değişmez; dosyalar ve bordro kapanan aydan hazırlanır.</p>
      <MonthLoaded query={closing}>{(data) => <Month key={month} companyId={companyId} month={month} closing={data} />}</MonthLoaded>
      <Year companyId={companyId} month={month} />
    </>
  );
}

function Month({ companyId, month, closing }: { companyId: number; month: Month; closing: MonthClosing }) {
  const { items } = closing;
  const list = { companyId, month };
  return (
    <>
      <Items {...list} title="Önce düzeltilecekler" look="ez-form-error" items={items.filter(({ isBlocker }) => isBlocker)} hint="Bunlar düzelmeden ay kapatılamaz." />
      <Items {...list} title="Uyarılar" look="ez-form-warning" items={items.filter(({ isBlocker }) => !isBlocker)} hint={closing.state === "Closed" ? "Ay bu uyarılarla kapatıldı." : "Kapatmayı engellemez."} />
      <ApprovalSection {...list} closing={closing} />
      <LaterChanges companyId={companyId} changes={closing.laterChanges} />
      <Movements companyId={companyId} movements={closing.movements} />
      <History records={closing.history} />
    </>
  );
}

type ItemsProps = { companyId: number; month: Month; title: string; look: string; hint: string; items: ClosingItem[] };

function Items({ companyId, month, title, look, hint, items }: ItemsProps) {
  if (items.length === 0) return null;
  return (
    <section className={look} aria-label={title}>
      <h2>{title} ({items.length})</h2>
      <p>{hint}</p>
      <ul>
        {items.map((item) => {
          const { text, screen } = describeItem(item);
          return (
            <li key={`${item.person?.id}-${item.issue}-${item.notice}-${item.gap}-${item.date}`}>
              {item.person && <strong>{nameOf(item.person)}: </strong>}{text} {screen && <Link to={screen.to(companyId, item.person?.id ?? 0, month)}>{screen.text}</Link>}
            </li>
          );
        })}
      </ul>
    </section>
  );
}

const nameOf = ({ firstName, lastName }: ClosingPerson) => `${firstName} ${lastName}`;

const PersonLink = ({ companyId, person }: { companyId: number; person: ClosingPerson }) => <Link to={paths.employee(companyId, person.id)}>{nameOf(person)}</Link>;

function LaterChanges({ companyId, changes }: { companyId: number; changes: MonthClosing["laterChanges"] }) {
  if (changes.length === 0) return null;
  return (
    <Section title="Kapanıştan sonra değişenler">
      <p className="ez-hint">Kapanan ayın sayıları bunlardan etkilenmez. Etkilemesi gerekiyorsa ay geri açılıp yeniden onaylanmalı.</p>
      <ul>{changes.map(({ person, change }) => <li key={`${person.id}-${change}`}><PersonLink companyId={companyId} person={person} />: {laterChanges[change]}</li>)}</ul>
    </Section>
  );
}

const describeMovement = ({ hiredOn, leftOn }: MonthClosing["movements"][number]) =>
  [hiredOn && `${formatDate(hiredOn)} günü işe girdi`, leftOn && `${formatDate(leftOn)} son çalışma günü`].filter(Boolean).join(", ");

const Movements = ({ companyId, movements }: { companyId: number; movements: MonthClosing["movements"] }) => (
  <Section title="Girenler ve ayrılanlar">
    {movements.length === 0
      ? <p className="ez-hint">Bu ay işe giren ya da ayrılan yok.</p>
      : (
        <ul>
          {movements.map((movement) => (
            <li key={`${movement.person.id}-${movement.hiredOn}-${movement.leftOn}`}><PersonLink companyId={companyId} person={movement.person} />: {describeMovement(movement)}</li>
          ))}
        </ul>
      )}
  </Section>
);

const History = ({ records }: { records: MonthClosing["history"] }) => (
  <Section title="Geçmiş">
    {records.length === 0
      ? <p className="ez-hint">Bu ay hiç kapatılmadı.</p>
      : (
        <ul className="ez-files">
          {records.map(({ id, closedAtUtc, closedBy, people, reopening }) => (
            <li key={id}>
              <p>{formatMoment(closedAtUtc)}: {closedBy} onaylayıp kapattı ({people} personel).</p>
              {reopening && (
                <>
                  <p>{formatMoment(reopening.atUtc)}: {reopening.by} ({roleLabels[reopening.role].toLocaleLowerCase("tr-TR")}) geri açtı, onay düştü.</p>
                  <p className="ez-hint">Gerekçe: {reopening.reason}</p>
                </>
              )}
            </li>
          ))}
        </ul>
      )}
  </Section>
);

/** Yılın ayları; unutulan ay bir bakışta görülür. Okunamazsa açık ayın kendisi yeter. */
function Year({ companyId, month }: { companyId: number; month: Month }) {
  const year = month.slice(0, 4);
  const months = useYearClosings(companyId, year).data;
  if (!months) return null;
  return (
    <Section title={`${year} ayları`}>
      <ul className="ez-grid">
        {months.map(({ month: number, state }) => {
          const listed = `${year}-${String(number).padStart(2, "0")}`;
          return <li key={listed}><Link to={paths.closing(companyId, listed)}>{formatMonth(listed)}</Link> <Badge tone={states[state].tone}>{states[state].name}</Badge></li>;
        })}
      </ul>
    </Section>
  );
}
