import { useState, type ReactNode } from "react";
import { Link } from "react-router";
import { useAdvisorPanel, type PanelCompany, type PanelStatus } from "../api/reminders";
import { AppBar } from "../firma/AppBar";
import { paths } from "../paths";
import { Badge } from "../ui/Badge";
import { Button, ButtonLink } from "../ui/Button";
import { Loaded } from "../ui/Loaded";
import { describeMonth, describePayroll, describeReminder, monthOf } from "./labels";
import { ReminderDialog } from "./ReminderDialog";

/** Müşavirin firmaları ve her birinin neyi beklediği. Buradan onay verilmez; onun için firmaya girilir. */
export function AdvisorPanelPage() {
  const panel = useAdvisorPanel();
  return (
    <div className="ez-page">
      <title>Müşavir paneli · Ekipzen</title>
      <AppBar />
      <main className="ez-page__main">
        <div className="ez-head">
          <h1>Müşavir paneli</h1>
          <div className="ez-head__actions"><ButtonLink variant="secondary" to={paths.home}>Firmalarım</ButtonLink></div>
        </div>
        <Loaded query={panel}>
          {(companies) => <Companies companies={companies} outdated={panel.isError} busy={panel.isFetching} onRetry={() => void panel.refetch()} />}
        </Loaded>
      </main>
    </div>
  );
}

type CompaniesProps = { companies: PanelCompany[]; outdated: boolean; busy: boolean; onRetry: () => void };

function Companies({ companies, outdated, busy, onRetry }: CompaniesProps) {
  const [reminded, setReminded] = useState<PanelCompany>();
  const unread = companies.filter(({ status }) => !status);
  if (companies.length === 0) {
    return (
      <section className="ez-empty">
        <h2>Müşaviri olduğunuz firma yok</h2>
        <p>Bir firma size müşavir erişimi verdiğinde burada görünür.</p>
      </section>
    );
  }

  return (
    <>
      <p className="ez-hint">Kapanmamış ayı olan firmalar üstte, sonra bordro onayınızı ve belge bekleyenler. Hatırlatma yalnız siz gönderince gider.</p>
      {(outdated || unread.length > 0) && (
        <div className="ez-retry">
          <div role="status">
            {outdated && <p>Liste yenilenemedi, en son okunan hali görünüyor.</p>}
            {unread.length > 0 && <p>Şu an okunamadığı için durumu bilinmeyenler: {unread.map(({ name }) => name).join(", ")}.</p>}
          </div>
          <Button variant="secondary" disabled={busy} onClick={onRetry}>{busy ? "Deneniyor…" : "Yeniden dene"}</Button>
        </div>
      )}
      <div className="ez-table-wrap">
        <table className="ez-table ez-table--top ez-table--stack">
          <thead>
            <tr>
              <th scope="col">Firma</th>
              <th scope="col">Kapatılacak ay</th>
              <th scope="col">Bordro onayınız</th>
              <th scope="col">Belgeler</th>
              <th scope="col">Hatırlatma</th>
            </tr>
          </thead>
          <tbody>
            {companies.map((company) => (
              <tr key={company.id}>
                <td><Link to={paths.company(company.id)}>{company.name}</Link></td>
                {company.status
                  ? <Status id={company.id} status={company.status} onRemind={() => setReminded(company)} />
                  : <td colSpan={4}><Badge tone="warning">Şu an okunamıyor</Badge></td>}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {reminded && <ReminderDialog company={reminded} onClose={() => setReminded(undefined)} />}
    </>
  );
}

type StatusProps = { id: number; status: PanelStatus; onRemind: () => void };

const Status = ({ id, status: { months, payrolls, expired, missing, concernsCompany, lastReminder }, onRemind }: StatusProps) => (
  <>
    <td data-label="Kapatılacak ay">
      <Waiting>{months.map((awaited) => <Link key={awaited.month} to={paths.closing(id, monthOf(awaited))}>{describeMonth(awaited)}</Link>)}</Waiting>
    </td>
    <td data-label="Bordro onayınız">
      <Waiting>{payrolls.map((awaited) => <Link key={awaited.month} to={paths.payroll(id, monthOf(awaited))}>{describePayroll(awaited)}</Link>)}</Waiting>
    </td>
    <td data-label="Belgeler">
      <Waiting>
        {[
          expired > 0 && <Badge key="expired" tone="danger">{expired} süresi dolmuş</Badge>,
          missing > 0 && <Link key="missing" to={paths.companyGaps(id)}>{missing} eksik</Link>,
        ].filter(Boolean)}
      </Waiting>
    </td>
    <td>
      <Button variant={concernsCompany ? "primary" : "secondary"} onClick={onRemind}>Hatırlat</Button>
      {lastReminder && <p className="ez-hint">{describeReminder(lastReminder)}</p>}
    </td>
  </>
);

const Waiting = ({ children }: { children: ReactNode[] }) => (children.length > 0 ? children : "Yok");
