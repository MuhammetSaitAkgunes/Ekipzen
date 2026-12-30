import { useMemo } from "react";
import { Outlet, useOutletContext, useParams } from "react-router";
import { ApiError } from "../api/client";
import { useCompanies, useCompany, type Company } from "../api/companies";
import { parseId } from "../paths";
import { Loaded } from "../ui/Loaded";
import { companyMenu } from "./menu";
import { NoAccess } from "./NoAccess";
import { Shell } from "./Shell";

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
  const hasOthers = companies.length > 1;
  const menu = useMemo(() => companyMenu(id, company.data, hasOthers), [id, company.data, hasOthers]);

  // Veri önceden okunmuş olsa da bakılır: erişim sayfa açıkken kapatılmış olabilir.
  if (company.error instanceof ApiError && company.error.status === 404) return <NoAccess />;

  return (
    <Shell title={name ?? "Firma"} companyName={name} menu={menu}>
      <Loaded query={company}>{(data) => <Outlet context={data} />}</Loaded>
    </Shell>
  );
}

/** Çerçevenin içindeki ekranların okuduğu firma. */
export const useOpenCompany = () => useOutletContext<Company>();
