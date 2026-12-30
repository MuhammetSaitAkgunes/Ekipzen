import { Link } from "react-router";
import { useMonthClosing, type MonthClosing } from "../api/closings";
import type { Month } from "../api/timesheets";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { addMonths, formatMonth, useMonth } from "../puantaj/month";
import { MonthHero } from "../puantaj/MonthHero";
import { MonthLoaded } from "../puantaj/MonthLoaded";
import { Avatar } from "../ui/Avatar";
import { Button, ButtonLink } from "../ui/Button";
import { formatShortDate, today } from "../ui/dates";
import { Empty } from "../ui/Empty";
import { FormError } from "../ui/form";
import { Icon } from "../ui/Icon";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { CloseDialog, ReopenDialog } from "./ClosingDialogs";
import { ClosingHero } from "./ClosingHero";
import { ClosingHistory } from "./ClosingHistory";
import { JobSection } from "./JobSection";
import { laterChanges, nameOf } from "./labels";
import { summarize } from "./summary";
import { useClosingSteps, type ClosingSteps } from "./useClosingSteps";

/** Bir ayın kapanışı: engelleyenler, uyarılar, firmanın onayı, geri açma ve geçmiş. İlk açılışta biten son ay görünür. */
export function ClosingPage() {
  const { id: companyId } = useOpenCompany();
  const { month } = useMonth(addMonths(today().slice(0, 7), -1));
  const closing = useMonthClosing(companyId, month);
  return (
    <>
      {!closing.data && <MonthHero companyId={companyId} month={month} page="Ay kapanışı" />}
      <MonthLoaded query={closing}>{(data) => <Month key={month} companyId={companyId} month={month} closing={data} />}</MonthLoaded>
    </>
  );
}

type Props = { companyId: number; month: Month; closing: MonthClosing };

function Month({ companyId, month, closing }: Props) {
  const steps = useClosingSteps(companyId, month, closing);
  const { warnings } = summarize(closing);
  return (
    <>
      <ClosingHero companyId={companyId} month={month} closing={closing} actions={<Actions companyId={companyId} month={month} closing={closing} steps={steps} />} />
      {steps.message && <Notice role="status"><p>{steps.message}</p></Notice>}
      <FormError error={steps.conflict} />
      <Lists companyId={companyId} month={month} closing={closing} />
      {steps.close && <CloseDialog month={month} people={closing.people} warnings={warnings} close={steps.close} onLeave={steps.leave} />}
      {steps.reopen && <ReopenDialog month={month} reopen={steps.reopen} onLeave={steps.leave} />}
    </>
  );
}

/** Kapatan firmanın yetkilisidir; geri açmayı müşavir de yapabilir. */
function Actions({ companyId, month, closing, steps: { askToClose, askToReopen } }: Props & { steps: ClosingSteps }) {
  const { role } = useOpenCompany();
  if (closing.state === "Closed") {
    return (
      <>
        <ButtonLink variant="moon" size="lg" icon="pay" to={paths.payroll(companyId, month)}>Bordroya geç</ButtonLink>
        <Button variant="night" icon="undo" onClick={askToReopen}>Ayı geri aç</Button>
      </>
    );
  }
  return (
    <>
      {role === "CompanyAdmin"
        ? <Button variant="moon" size="lg" icon="lock" disabled={!askToClose} onClick={askToClose}>Ayı kapat</Button>
        : <p>Ayı firmanın yetkilisi kapatır.</p>}
      <ButtonLink variant="night" icon="grid" to={paths.timesheets(companyId, month)} aria-label={`Puantaj: ${formatMonth(month)}`}>Puantaj</ButtonLink>
    </>
  );
}

function Lists({ companyId, month, closing }: Props) {
  const { blockers, warnings } = summarize(closing);
  const isClosed = closing.state === "Closed";
  const work = (
    <div>
      <JobSection companyId={companyId} month={month} title="Önce düzeltilecekler" tone="danger" items={blockers} help={<p>Bunlar düzelmeden ay kapatılamaz. Düzelen satır kendiliğinden kalkar.</p>} />
      <LaterChanges companyId={companyId} changes={closing.laterChanges} />
      <JobSection
        companyId={companyId} month={month} title="Uyarılar" tone="warning" items={warnings}
        help={<p>{isClosed ? "Ay bu uyarılarla kapatıldı." : "Kapatmayı engellemez."} Ücreti olmayan kişinin bordrosu hesaplanamaz.</p>}
      />
      {blockers.length + warnings.length + closing.laterChanges.length === 0 && <Empty title={isClosed ? "Uyarı yok" : "Düzeltilecek iş yok"} />}
    </div>
  );
  if (closing.movements.length + closing.history.length === 0) return work;
  return (
    <div className="ez-cols">
      {work}
      <div>
        <ClosingHistory records={closing.history} />
        <Movements companyId={companyId} movements={closing.movements} />
      </div>
    </div>
  );
}

function LaterChanges({ companyId, changes }: { companyId: number; changes: MonthClosing["laterChanges"] }) {
  if (changes.length === 0) return null;
  return (
    <Section title="Kapanıştan sonra değişenler" count={changes.length} help={<p>Kapanan ayın sayıları değişmez. Değişmesi gerekiyorsa ayı geri açıp yeniden onaylayın.</p>} flush>
      <ul>
        {changes.map(({ person, change }) => (
          <li key={`${person.id}-${change}`} className="ez-task">
            <Avatar name={nameOf(person)} />
            <div><strong>{nameOf(person)}</strong><p>{laterChanges[change]}</p></div>
            <ButtonLink variant="quiet" to={paths.employee(companyId, person.id)} aria-label={`Kartı aç: ${nameOf(person)}`}>Kartı aç</ButtonLink>
          </li>
        ))}
      </ul>
    </Section>
  );
}

function Movements({ companyId, movements }: { companyId: number; movements: MonthClosing["movements"] }) {
  if (movements.length === 0) return null;
  return (
    <Section title="İşe girenler ve ayrılanlar" flush>
      <ul className="ez-people">
        {movements.map(({ person, hiredOn, leftOn }) => (
          <li key={`${person.id}-${hiredOn}-${leftOn}`}>
            <Link to={paths.employee(companyId, person.id)}>
              <Avatar name={nameOf(person)} look="small" />
              <span>{nameOf(person)}</span>
              <span className="ez-moves">
                {hiredOn && <span className="ez-move"><Icon name="personIn" size={18} /><span className="ez-sr">, işe girdi: </span>{formatShortDate(hiredOn)}</span>}
                {leftOn && <span className="ez-move"><Icon name="personOut" size={18} /><span className="ez-sr">, son çalışma günü: </span>{formatShortDate(leftOn)}</span>}
              </span>
            </Link>
          </li>
        ))}
      </ul>
    </Section>
  );
}
