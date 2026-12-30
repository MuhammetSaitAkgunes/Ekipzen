import { Link } from "react-router";
import { useExpiringDocuments, type ExpiringDocument, type ExpiringDocuments } from "../api/expiry";
import { OfficePage } from "../firma/OfficePage";
import { paths } from "../paths";
import { Avatar } from "../ui/Avatar";
import { Badge } from "../ui/Badge";
import { formatDate } from "../ui/dates";
import { Empty } from "../ui/Empty";
import { Chip, Hero } from "../ui/Hero";
import { Loaded } from "../ui/Loaded";
import { RetryNotice } from "../ui/RetryNotice";
import { endSentence } from "../ui/text";

/** Süresi yaklaşan ve geçen belgeler, kişinin bütün firmaları tek listede. Bildirim e-postası bu sayfaya getirir. */
export function ExpiringDocumentsPage() {
  const expiring = useExpiringDocuments();
  return (
    <OfficePage title="Belge süreleri">
      <Hero
        title="Belge süreleri"
        chips={expiring.data && <Counts documents={expiring.data.documents} />}
        help={expiring.data && <p>Süresi geçenler ve son tarihine {expiring.data.warningDays} gün ya da daha az kalanlar. Yenisini yükleyince ya da belgeyi geri çekince listeden düşer.</p>}
      />
      <Loaded query={expiring}>
        {(data) => <Results data={data} busy={expiring.isFetching} onRetry={() => void expiring.refetch()} />}
      </Loaded>
    </OfficePage>
  );
}

function Counts({ documents }: { documents: ExpiringDocument[] }) {
  const expired = documents.filter(({ daysLeft }) => daysLeft < 0).length;
  const near = documents.length - expired;
  return (
    <>
      {expired > 0 && <Chip icon="alert">{expired} süresi geçmiş</Chip>}
      {near > 0 && <Chip icon="clock">{near} yaklaşıyor</Chip>}
    </>
  );
}

type ResultsProps = { data: ExpiringDocuments; busy: boolean; onRetry: () => void };

function Results({ data: { warningDays, companies, documents }, busy, onRetry }: ResultsProps) {
  const unread = companies.filter((company) => !company.available).map(({ name }) => name);
  return (
    <>
      {unread.length > 0 && (
        <RetryNotice busy={busy} onRetry={onRetry}><p>Şu an okunamayan firmaların belgeleri listede yok: {endSentence(unread.join(", "))}</p></RetryNotice>
      )}
      {documents.length === 0
        ? <Nothing warningDays={warningDays} complete={unread.length === 0} />
        : <Documents documents={documents} severalCompanies={companies.length > 1} />}
    </>
  );
}

const Nothing = ({ warningDays, complete }: { warningDays: number; complete: boolean }) => (
  <div role="status">
    <Empty title={complete ? "Süresi yaklaşan belge yok" : "Okunabilen firmalarda süresi yaklaşan belge yok"}>
      <p>Son tarihi girilmiş belgeler, süreleri dolmadan {warningDays} gün önce burada görünür.</p>
    </Empty>
  </div>
);

const Documents = ({ documents, severalCompanies }: { documents: ExpiringDocument[]; severalCompanies: boolean }) => (
  <div className="ez-table-wrap">
    <table className="ez-table ez-table--stack">
      <thead>
        <tr>
          <th scope="col">Personel</th>
          {severalCompanies && <th scope="col">Firma</th>}
          <th scope="col">Belge</th>
          <th scope="col">Son tarih</th>
          <th scope="col">Durum</th>
        </tr>
      </thead>
      <tbody>
        {documents.map((document) => (
          <tr key={`${document.companyId}/${document.documentId}`}>
            <td><div className="ez-who"><Avatar name={document.employeeName} look="small" /><Link to={paths.employee(document.companyId, document.employeeId)}>{document.employeeName}</Link></div></td>
            {severalCompanies && <td>{document.companyName}</td>}
            <td>{document.typeName}</td>
            <td data-label="Son tarih" className="ez-fit">{formatDate(document.expiresOn)}</td>
            <td className="ez-fit"><TimeLeft days={document.daysLeft} /></td>
          </tr>
        ))}
      </tbody>
    </table>
  </div>
);

function TimeLeft({ days }: { days: number }) {
  if (days < 0) return <Badge tone="danger">{-days} gün geçti</Badge>;
  return <Badge tone="warning" icon="clock">{days === 0 ? "Bugün son gün" : `${days} gün kaldı`}</Badge>;
}
