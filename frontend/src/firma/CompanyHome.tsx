import { roleLabels } from "../api/companies";
import { useOpenCompany } from "./CompanyFrame";

export function CompanyHome() {
  const company = useOpenCompany();
  return (
    <>
      <h1>Başlangıç</h1>
      <section className="ez-empty">
        <h2>Henüz kayıt yok</h2>
        <p>Personel kayıtları ve belgeleri burada yer alacak.</p>
        <p className="ez-hint">Bu firmadaki rolünüz: {roleLabels[company.role]}</p>
      </section>
    </>
  );
}
