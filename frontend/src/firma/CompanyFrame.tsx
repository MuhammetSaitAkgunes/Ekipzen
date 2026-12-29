import { NavLink, Outlet, useOutletContext, useParams } from "react-router";
import { ApiError } from "../api/client";
import { useCompanies, useCompany, type Company } from "../api/companies";
import { canReadOpenings } from "../api/documentOpenings";
import { parseId, paths } from "../paths";
import { Loaded } from "../ui/Loaded";
import { AppBar } from "./AppBar";
import { NoAccess } from "./NoAccess";

/** Açık firma yalnız adresten okunur; iki sekmede iki firma açıkken biri ötekini değiştirmez. */
export function CompanyFrame() {
  const id = parseId(useParams().companyId);
  return id === null ? <NoAccess /> : <Frame key={id} id={id} />;
}

function Frame({ id }: { id: number }) {
  const company = useCompany(id);
  const companies = useCompanies().data ?? [];
  // Firmanın verisine ulaşılamasa da kişi hangi firmada olduğunu görmeli.
  const name = company.data?.name ?? companies.find((listed) => listed.id === id)?.name;

  // Veri önceden okunmuş olsa da bakılır: erişim sayfa açıkken kapatılmış olabilir.
  if (company.error instanceof ApiError && company.error.status === 404) return <NoAccess />;

  return (
    <div className="ez-page">
      <title>{`${name ?? "Firma"} · Ekipzen`}</title>
      <AppBar companyName={name} />
      <div className="ez-frame">
        <nav className="ez-menu" aria-label="Firma menüsü">
          <NavLink to={paths.company(id)} end>Başlangıç</NavLink>
          <NavLink to={paths.employees(id)}>Personel</NavLink>
          <NavLink to={paths.submissions(id)}>Gelen belgeler</NavLink>
          <NavLink to={paths.leaves(id)}>İzinler</NavLink>
          <NavLink to={paths.workPatterns(id)}>Çalışma düzeni</NavLink>
          <NavLink to={paths.timesheets(id)}>Puantaj</NavLink>
          <NavLink to={paths.closing(id)}>Ay kapanışı</NavLink>
          <NavLink to={paths.payroll(id)}>Bordro</NavLink>
          <NavLink to={paths.payrollFiles(id)}>Bordro dosyaları</NavLink>
          <NavLink to={paths.payRules(id)}>Hesap kuralları</NavLink>
          <NavLink to={paths.companyGaps(id)}>Eksik belgeler</NavLink>
          <NavLink to={paths.expiringDocuments}>Belge süreleri</NavLink>
          <OpeningsLink company={company.data} />
          <PanelLink company={company.data} />
          {companies.length > 1 && <NavLink to={paths.home} end className="ez-menu__switch">Firmalarım</NavLink>}
        </nav>
        <main className="ez-page__main">
          <Loaded query={company}>{(data) => <Outlet context={data} />}</Loaded>
        </main>
      </div>
    </div>
  );
}

const OpeningsLink = ({ company }: { company: Company | undefined }) =>
  company && canReadOpenings(company.role) ? <NavLink to={paths.documentOpenings(company.id)}>Belge erişim kaydı</NavLink> : null;

const PanelLink = ({ company }: { company: Company | undefined }) =>
  company?.role === "Advisor" ? <NavLink to={paths.advisorPanel}>Müşavir paneli</NavLink> : null;

/** Çerçevenin içindeki ekranların okuduğu firma. */
export const useOpenCompany = () => useOutletContext<Company>();
