import { Link } from "react-router";
import { useExpiringDocuments, type ExpiringDocument, type ExpiringDocuments } from "../api/expiry";
import { AppBar } from "../firma/AppBar";
import { paths } from "../paths";
import { Badge } from "../ui/Badge";
import { Button, ButtonLink } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { Loaded } from "../ui/Loaded";

/** Süresi yaklaşan ve geçen belgeler, kişinin bütün firmaları tek listede. Bildirim e-postası bu sayfaya getirir. */
export function ExpiringDocumentsPage() {
  const expiring = useExpiringDocuments();
  return (
    <div className="ez-page">
      <title>Belge süreleri · Ekipzen</title>
      <AppBar />
      <main className="ez-page__main">
        <div className="ez-head">
          <h1>Belge süreleri</h1>
          <div className="ez-head__actions"><ButtonLink variant="secondary" to={paths.home}>Firmalarım</ButtonLink></div>
        </div>
        <Loaded query={expiring}>
          {(data) => <Results data={data} busy={expiring.isFetching} onRetry={() => void expiring.refetch()} />}
        </Loaded>
      </main>
    </div>
  );
}

type ResultsProps = { data: ExpiringDocuments; busy: boolean; onRetry: () => void };

function Results({ data: { warningDays, companies, documents }, busy, onRetry }: ResultsProps) {
  const unread = companies.filter((company) => !company.available);
  return (
    <>
      {unread.length > 0 && (
        <div className="ez-retry" role="status">
          <p className="ez-hint">Şu an okunamayan firmaların belgeleri listede yok: {unread.map((company) => company.name).join(", ")}.</p>
          <Button variant="secondary" disabled={busy} onClick={onRetry}>{busy ? "Deneniyor…" : "Yeniden dene"}</Button>
        </div>
      )}
      {documents.length === 0
        ? <Nothing warningDays={warningDays} complete={unread.length === 0} />
        : <Documents documents={documents} severalCompanies={companies.length > 1} />}
      {documents.length > 0 && (
        <p className="ez-hint">
          Süresi geçenler ve son tarihine {warningDays} gün ya da daha az kalanlar. Yenisini daha ileri bir tarihle yüklediğinizde
          ya da belgeyi geri çektiğinizde listeden düşer.
        </p>
      )}
    </>
  );
}

const Nothing = ({ warningDays, complete }: { warningDays: number; complete: boolean }) => (
  <section className="ez-empty" role="status">
    <h2>{complete ? "Süresi yaklaşan belge yok" : "Okunabilen firmalarda süresi yaklaşan belge yok"}</h2>
    <p>Son tarihi girilmiş belgeler, süreleri dolmadan {warningDays} gün önce burada görünür.</p>
  </section>
);

const Documents = ({ documents, severalCompanies }: { documents: ExpiringDocument[]; severalCompanies: boolean }) => (
  <div className="ez-table-wrap">
    <table className="ez-table">
      <thead>
        <tr>
          <th scope="col">Personel</th>
          {severalCompanies && <th scope="col">Firma</th>}
          <th scope="col">Belge</th>
          <th scope="col" className="ez-wide">Son tarih</th>
          <th scope="col">Durum</th>
        </tr>
      </thead>
      <tbody>
        {documents.map((document) => (
          <tr key={`${document.companyId}/${document.documentId}`}>
            <td><Link to={paths.employee(document.companyId, document.employeeId)}>{document.employeeName}</Link></td>
            {severalCompanies && <td>{document.companyName}</td>}
            <td>{document.typeName}</td>
            <td className="ez-wide">{formatDate(document.expiresOn)}</td>
            <td><TimeLeft days={document.daysLeft} /></td>
          </tr>
        ))}
      </tbody>
    </table>
  </div>
);

function TimeLeft({ days }: { days: number }) {
  if (days < 0) return <Badge tone="danger">{-days} gün geçti</Badge>;
  return <Badge tone="warning">{days === 0 ? "Bugün son gün" : `${days} gün kaldı`}</Badge>;
}
