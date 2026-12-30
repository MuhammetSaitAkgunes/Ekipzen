import { Link } from "react-router";
import { roleLabels } from "../api/companies";
import { useCompanyLeaves } from "../api/leaves";
import { usePendingSubmissions } from "../api/submissions";
import { paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { Folder } from "../ui/Drawings";
import { Empty } from "../ui/Empty";
import { Chip, Hero } from "../ui/Hero";
import { Icon, type IconName } from "../ui/Icon";
import { Section } from "../ui/Section";
import { useOpenCompany } from "./CompanyFrame";

const WaitingLink = ({ to, icon, count, name }: { to: string; icon: IconName; count: number; name: string }) => (
  <li>
    <Link to={to}>
      <span className="ez-ico"><Icon name={icon} /></span>
      <strong><span className="ez-big">{count}</span> {name}</strong>
      <Icon name="right" size={18} />
    </Link>
  </li>
);

/** Karar bekleyen işlerin sayısı; e-posta gitmediği için firma onları burada görür. */
function Waiting({ companyId }: { companyId: number }) {
  const leaves = useCompanyLeaves(companyId, "Pending", 1).data?.total ?? 0;
  const documents = usePendingSubmissions(companyId).data?.length ?? 0;
  if (leaves + documents === 0) return null;
  return (
    <Section title="Karar bekleyenler" flush>
      <ul className="ez-links">
        {leaves > 0 && <WaitingLink to={paths.leaves(companyId)} icon="sun" count={leaves} name="izin talebi" />}
        {documents > 0 && <WaitingLink to={paths.submissions(companyId)} icon="inbox" count={documents} name="gelen belge" />}
      </ul>
    </Section>
  );
}

export function CompanyHome() {
  const company = useOpenCompany();
  return (
    <>
      <Hero title="Başlangıç" chips={<Chip icon="person">{roleLabels[company.role]}</Chip>} />
      <Waiting companyId={company.id} />
      <Empty title="Personel" drawing={<Folder />} actions={<ButtonLink icon="team" to={paths.employees(company.id)}>Personel listesini aç</ButtonLink>}>
        <p>Firmanın personelini ekleyin, bilgilerini tamamlayın ve arayın.</p>
      </Empty>
    </>
  );
}
