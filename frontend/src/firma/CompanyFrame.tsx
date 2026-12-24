import { NavLink, Outlet, useOutletContext, useParams } from "react-router";
import { ApiError } from "../api/client";
import { useCompanies, useCompany, type Company } from "../api/companies";
import { paths } from "../paths";
import { Loaded } from "../ui/Loaded";
import { AppBar } from "./AppBar";
import { NoAccess } from "./NoAccess";

const MAX_ID = 2_147_483_647;

/** Sunucuda `int` olmayan adres hiçbir firma ucuna uymaz. */
const parseId = (text = "") => (/^[1-9]\d{0,9}$/.test(text) && Number(text) <= MAX_ID ? Number(text) : null);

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
          {companies.length > 1 && <NavLink to={paths.home} end className="ez-menu__switch">Firmalarım</NavLink>}
        </nav>
        <main className="ez-page__main">
          <Loaded query={company}>{(data) => <Outlet context={data} />}</Loaded>
        </main>
      </div>
    </div>
  );
}

/** Çerçevenin içindeki ekranların okuduğu firma. */
export const useOpenCompany = () => useOutletContext<Company>();
