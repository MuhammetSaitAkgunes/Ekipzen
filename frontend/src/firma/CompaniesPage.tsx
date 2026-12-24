import { Link, Navigate } from "react-router";
import { roleLabels, useCompanies, type CompanyListItem } from "../api/companies";
import { paths } from "../paths";
import { Badge } from "../ui/Badge";
import { Loaded } from "../ui/Loaded";
import { Message } from "../ui/Message";
import { AppBar } from "./AppBar";

export function CompaniesPage() {
  const companies = useCompanies();

  // Tek firması olan kişinin seçeceği bir şey yoktur.
  const [only, ...others] = companies.data ?? [];
  if (only?.available && others.length === 0) return <Navigate to={paths.company(only.id)} replace />;

  return (
    <div className="ez-page">
      <title>Firmalarım · Ekipzen</title>
      <AppBar />
      <main className="ez-page__main">
        <Loaded query={companies}>{(items) => <Companies items={items} />}</Loaded>
      </main>
    </div>
  );
}

function Companies({ items }: { items: CompanyListItem[] }) {
  if (items.length === 0) {
    return (
      <Message title="Açık bir firmanız yok">
        <p>Bir firmaya erişiminiz açıldığında burada görünür. Erişiminiz olması gerekiyorsa Ekipzen'e başvurun.</p>
      </Message>
    );
  }

  return (
    <>
      <h1>Firmalarım</h1>
      <div className="ez-table-wrap">
        <table className="ez-table">
          <thead>
            <tr><th scope="col">Firma</th><th scope="col">Rolünüz</th></tr>
          </thead>
          <tbody>
            {items.map((company) => (
              <tr key={company.id}>
                <td>
                  <Link to={paths.company(company.id)}>{company.name}</Link>
                  {!company.available && <Badge tone="warning">Şu an okunamıyor</Badge>}
                </td>
                <td>{roleLabels[company.role]}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p className="ez-hint">Bir firmayı yeni sekmede açarsanız iki firmada yan yana çalışabilirsiniz.</p>
    </>
  );
}
