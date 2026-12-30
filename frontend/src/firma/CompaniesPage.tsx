import { Link, Navigate } from "react-router";
import { roleLabels, useCompanies, type CompanyListItem } from "../api/companies";
import { paths } from "../paths";
import { Avatar } from "../ui/Avatar";
import { Badge } from "../ui/Badge";
import { Hero } from "../ui/Hero";
import { Loaded } from "../ui/Loaded";
import { Message } from "../ui/Message";
import { RetryNotice } from "../ui/RetryNotice";
import { OfficePage } from "./OfficePage";

/** Çalışan firmanın ekranlarına değil kendi sayfasına girer. */
const addressOf = ({ id, role }: CompanyListItem) => (role === "Employee" ? paths.myLeaves(id) : paths.company(id));

export function CompaniesPage() {
  const companies = useCompanies();

  // Tek firması olan kişinin seçeceği bir şey yoktur.
  const [only, ...others] = companies.data ?? [];
  if (only?.available && others.length === 0) return <Navigate to={addressOf(only)} replace />;

  return (
    <OfficePage title="Firmalarım">
      <Loaded query={companies}>{(items) => <Companies items={items} busy={companies.isFetching} onRetry={() => void companies.refetch()} />}</Loaded>
    </OfficePage>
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

  return (
    <>
      <Hero title="Firmalarım" lead={`${items.length} firma`} help={<p>Bir firmayı yeni sekmede açarsanız iki firmada yan yana çalışabilirsiniz.</p>} />
      {items.some((company) => !company.available) && (
        <RetryNotice busy={busy} onRetry={onRetry}><p>Okunamayan firmalara şu an ulaşılamıyor.</p></RetryNotice>
      )}
      <div className="ez-table-wrap">
        <table className="ez-table">
          <thead>
            <tr><th scope="col">Firma</th><th scope="col">Rolünüz</th></tr>
          </thead>
          <tbody>
            {items.map((company) => (
              <tr key={`${company.id}-${company.role}`}>
                <td>
                  <div className="ez-who">
                    <Avatar name={company.name} look="firm" />
                    <div>
                      <Link to={addressOf(company)}>{company.name}</Link>
                      {!company.available && <div><Badge tone="warning">Şu an okunamıyor</Badge></div>}
                    </div>
                  </div>
                </td>
                <td>{roleLabels[company.role]}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  );
}
