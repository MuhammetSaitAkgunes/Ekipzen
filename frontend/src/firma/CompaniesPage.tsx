import { Link, Navigate } from "react-router";
import { roleLabels, useCompanies, type CompanyListItem } from "../api/companies";
import { paths } from "../paths";
import { Badge } from "../ui/Badge";
import { Button, ButtonLink } from "../ui/Button";
import { Loaded } from "../ui/Loaded";
import { Message } from "../ui/Message";
import { AppBar } from "./AppBar";

/** Çalışan firmanın ekranlarına değil kendi sayfasına girer. */
const addressOf = ({ id, role }: CompanyListItem) => (role === "Employee" ? paths.myLeaves(id) : paths.company(id));

export function CompaniesPage() {
  const companies = useCompanies();

  // Tek firması olan kişinin seçeceği bir şey yoktur.
  const [only, ...others] = companies.data ?? [];
  if (only?.available && others.length === 0) return <Navigate to={addressOf(only)} replace />;

  return (
    <div className="ez-page">
      <title>Firmalarım · Ekipzen</title>
      <AppBar />
      <main className="ez-page__main">
        <Loaded query={companies}>{(items) => <Companies items={items} busy={companies.isFetching} onRetry={() => void companies.refetch()} />}</Loaded>
      </main>
    </div>
  );
}

type CompaniesProps = { items: CompanyListItem[]; busy: boolean; onRetry: () => void };

function Companies({ items, busy, onRetry }: CompaniesProps) {
  if (items.length === 0) {
    return (
      <Message title="Açık bir firmanız yok">
        <p>Bir firmaya erişiminiz açıldığında burada görünür. Çalışansanız firmanıza, değilseniz Ekipzen'e başvurun.</p>
      </Message>
    );
  }

  const isAdvisor = items.some(({ role }) => role === "Advisor");
  return (
    <>
      <div className="ez-head">
        <h1>Firmalarım</h1>
        {items.some(({ role }) => role !== "Employee") && (
          <div className="ez-head__actions">
            <ButtonLink variant="secondary" to={paths.expiringDocuments}>Belge süreleri</ButtonLink>
            <ButtonLink variant={isAdvisor ? "secondary" : "primary"} to={paths.allGaps}>Eksik belgeler</ButtonLink>
            {isAdvisor && <ButtonLink to={paths.advisorPanel}>Müşavir paneli</ButtonLink>}
          </div>
        )}
      </div>
      <div className="ez-table-wrap">
        <table className="ez-table">
          <thead>
            <tr><th scope="col">Firma</th><th scope="col">Rolünüz</th></tr>
          </thead>
          <tbody>
            {items.map((company) => (
              <tr key={`${company.id}-${company.role}`}>
                <td>
                  <Link to={addressOf(company)}>{company.name}</Link>
                  {!company.available && <Badge tone="warning">Şu an okunamıyor</Badge>}
                </td>
                <td>{roleLabels[company.role]}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {items.some((company) => !company.available) && (
        <div className="ez-retry">
          <p className="ez-hint">Okunamayan firmalara şu an ulaşılamıyor. Biraz sonra yeniden deneyebilirsiniz.</p>
          <Button variant="secondary" disabled={busy} onClick={onRetry}>{busy ? "Deneniyor…" : "Yeniden dene"}</Button>
        </div>
      )}
      <p className="ez-hint">Bir firmayı yeni sekmede açarsanız iki firmada yan yana çalışabilirsiniz.</p>
    </>
  );
}
