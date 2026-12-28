import { Link } from "react-router";
import { roleLabels } from "../api/companies";
import { useCompanyLeaves } from "../api/leaves";
import { usePendingSubmissions } from "../api/submissions";
import { paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { Section } from "../ui/Section";
import { useOpenCompany } from "./CompanyFrame";

/** Karar bekleyen işlerin sayısı; e-posta gitmediği için firma onları burada görür. */
function Waiting({ companyId }: { companyId: number }) {
  const leaves = useCompanyLeaves(companyId, "Pending", 1).data?.total ?? 0;
  const documents = usePendingSubmissions(companyId).data?.length ?? 0;
  if (leaves + documents === 0) return null;
  return (
    <Section title="Karar bekleyenler">
      <ul className="ez-links">
        {leaves > 0 && <li><Link to={paths.leaves(companyId)}>{leaves} izin talebi</Link></li>}
        {documents > 0 && <li><Link to={paths.submissions(companyId)}>{documents} gelen belge</Link></li>}
      </ul>
    </Section>
  );
}

export function CompanyHome() {
  const company = useOpenCompany();
  return (
    <>
      <h1>Başlangıç</h1>
      <Waiting companyId={company.id} />
      <section className="ez-empty">
        <h2>Personel</h2>
        <p>Firmanın personelini ekleyin, bilgilerini tamamlayın ve arayın.</p>
        <ButtonLink to={paths.employees(company.id)}>Personel listesini aç</ButtonLink>
        <p className="ez-hint">Bu firmadaki rolünüz: {roleLabels[company.role]}</p>
      </section>
    </>
  );
}
