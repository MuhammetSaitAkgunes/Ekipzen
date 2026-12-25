import { roleLabels } from "../api/companies";
import { paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { useOpenCompany } from "./CompanyFrame";

export function CompanyHome() {
  const company = useOpenCompany();
  return (
    <>
      <h1>Başlangıç</h1>
      <section className="ez-empty">
        <h2>Personel</h2>
        <p>Firmanın personelini ekleyin, bilgilerini tamamlayın ve arayın.</p>
        <ButtonLink to={paths.employees(company.id)}>Personel listesini aç</ButtonLink>
        <p className="ez-hint">Bu firmadaki rolünüz: {roleLabels[company.role]}</p>
      </section>
    </>
  );
}
