import { useState } from "react";
import { Link } from "react-router";
import { useAdvisorPanel, type PanelCompany, type ReminderChannel } from "../api/reminders";
import { OfficePage } from "../firma/OfficePage";
import { paths } from "../paths";
import { Avatar } from "../ui/Avatar";
import { Empty } from "../ui/Empty";
import { Hero } from "../ui/Hero";
import { Icon } from "../ui/Icon";
import { Loaded } from "../ui/Loaded";
import { RetryNotice } from "../ui/RetryNotice";
import { FirmRow } from "./FirmRow";
import { DoneHero, PAGE, PanelHero } from "./PanelHero";
import { ReminderDialog } from "./ReminderDialog";
import { triage, type Job, type ReadCompany, type Triage } from "./triage";

/** Müşavirin firmaları ve her birinin neyi beklediği. Buradan onay verilmez; onun için firmaya girilir. */
export function AdvisorPanelPage() {
  const panel = useAdvisorPanel();
  return (
    <OfficePage title={PAGE} forAdvisor>
      {!panel.data?.length && <Hero title={PAGE} />}
      <Loaded query={panel}>
        {(companies) => (companies.length === 0
          ? <Empty title="Müşaviri olduğunuz firma yok"><p>Bir firma size müşavir erişimi verdiğinde burada görünür.</p></Empty>
          : <Companies companies={companies} outdated={panel.isError} busy={panel.isFetching} onRetry={() => void panel.refetch()} />)}
      </Loaded>
    </OfficePage>
  );
}

type CompaniesProps = { companies: PanelCompany[]; outdated: boolean; busy: boolean; onRetry: () => void };

function Companies({ companies, outdated, busy, onRetry }: CompaniesProps) {
  const [filter, setFilter] = useState<Job>();
  const triaged = triage(companies);
  const { unread, done } = triaged;
  return (
    <>
      {done.length === companies.length ? <DoneHero count={companies.length} /> : <PanelHero count={companies.length} triaged={triaged} filter={filter} onFilter={setFilter} />}
      {(outdated || unread.length > 0) && (
        <RetryNotice busy={busy} onRetry={onRetry}>
          {outdated && <p>Liste yenilenemedi, en son okunan hali görünüyor.</p>}
          {unread.length > 0 && <p><strong>{unread.map(({ name }) => name).join(", ")}</strong> şu an okunamıyor.</p>}
        </RetryNotice>
      )}
      <Lists triaged={triaged} filter={filter} />
    </>
  );
}

/** Seçilen sayının firmaları; sayı seçilmediyse önce bekleyenler, altında işi olmayanlar. */
const listsFor = (triaged: Triage, filter: Job | undefined) => ({
  shown: filter === "done" ? [] : triaged[filter ?? "waiting"],
  done: filter === undefined || filter === "done" ? triaged.done : [],
});

function Lists({ triaged, filter }: { triaged: Triage; filter: Job | undefined }) {
  const [reminded, setReminded] = useState<{ company: PanelCompany; channel: ReminderChannel }>();
  const { shown, done } = listsFor(triaged, filter);
  return (
    <>
      {filter && <p className="ez-sr" role="status">{triaged[filter].length} firma gösteriliyor</p>}
      {shown.length > 0 && <Waiting companies={shown} onRemind={(company, channel) => setReminded({ company, channel })} />}
      {done.length > 0 && <Done companies={done} hasTitle={triaged.waiting.length > 0} />}
      {shown.length + done.length === 0 && <Empty title="Bu sayıda firma yok" />}
      {reminded && <ReminderDialog {...reminded} onClose={() => setReminded(undefined)} />}
    </>
  );
}

const Waiting = ({ companies, onRemind }: { companies: ReadCompany[]; onRemind: (company: ReadCompany, channel: ReminderChannel) => void }) => (
  <section className="ez-section" aria-label="İşi olan firmalar">
    <h2 className="ez-sr">İşi olan firmalar</h2>
    <div className="ez-firmhead" aria-hidden="true"><span>Firma</span><span>Ay kapanışı</span><span>Bordro onayı</span><span>Belgeler</span><span>Hatırlat</span></div>
    <ul className="ez-firms">
      {companies.map((company) => <FirmRow key={company.id} company={company} onRemind={(channel) => onRemind(company, channel)} />)}
    </ul>
  </section>
);

const Done = ({ companies, hasTitle }: { companies: ReadCompany[]; hasTitle: boolean }) => (
  <section className="ez-lines" aria-label="Tamam">
    <h2 className={hasTitle ? undefined : "ez-sr"}>Tamam</h2>
    <ul className="ez-done">
      {companies.map(({ id, name }) => <li key={id}><Link to={paths.company(id)}><Avatar name={name} /><span>{name}</span><Icon name="check" size={22} /></Link></li>)}
    </ul>
  </section>
);
