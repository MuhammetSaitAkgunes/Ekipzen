import { useLocation } from "react-router";
import type { Employee } from "../api/employees";
import { DocumentsSection } from "../belgeler/DocumentsSection";
import { PayRulesSection } from "../hesap/PayRulesSection";
import { PayrollStatusSection } from "../hesap/PayrollStatusSection";
import { WagesSection } from "../hesap/WagesSection";
import { GarnishmentsSection } from "../icra/GarnishmentsSection";
import { LeavesSection } from "../izin/LeavesSection";
import { WorkPatternSection } from "../izin/WorkPatternSection";
import { LeftOutNotice } from "../kapanis/LeftOutNotice";
import { paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { Section } from "../ui/Section";
import { CardFields } from "./CardFields";
import { cardSections } from "./fields";
import { LoginSection } from "./LoginSection";
import { OpenEmployee } from "./OpenEmployee";
import { PastEmployments } from "./PastEmployments";
import { StatusBadge } from "./StatusBadge";

export const EmployeePage = () => (
  <OpenEmployee>{(employee, companyId) => <Card employee={employee} companyId={companyId} />}</OpenEmployee>
);

/** Personelin sayfası. Personele bağlı her iş (belgeler, icra, izin) kendi `Section` bileşenini en alta ekler. */
function Card({ employee: card, companyId }: { employee: Employee; companyId: number }) {
  const { id, employee, pastEmployments } = card;
  const saved = (useLocation().state as { saved?: boolean } | null)?.saved;

  return (
    <>
      <div className="ez-head">
        <h1>{employee.firstName} {employee.lastName}</h1>
        <StatusBadge terminationDate={employee.terminationDate} />
        <div className="ez-head__actions">
          <ButtonLink variant="secondary" to={paths.employees(companyId)}>Personel listesi</ButtonLink>
          {employee.terminationDate && <ButtonLink variant="secondary" to={paths.rehireEmployee(companyId, id)}>Yeniden işe al</ButtonLink>}
          <ButtonLink to={paths.editEmployee(companyId, id)}>Düzelt</ButtonLink>
        </div>
      </div>
      {saved && <p className="ez-notice" role="status">Kaydedildi.</p>}
      <LeftOutNotice companyId={companyId} employeeId={id} />
      {cardSections.map((section) => (
        <Section key={section.title} title={section.title}>
          <CardFields companyId={companyId} fields={section.fields} card={employee} />
        </Section>
      ))}
      {pastEmployments.length > 0 && <PastEmployments companyId={companyId} employee={card} />}
      <DocumentsSection companyId={companyId} employeeId={id} />
      <GarnishmentsSection companyId={companyId} employeeId={id} />
      <LeavesSection companyId={companyId} employeeId={id} />
      <LoginSection companyId={companyId} employeeId={id} knownEmail={employee.email} />
      <WorkPatternSection owner={{ companyId, employeeId: id }} title="Kişinin çalışma düzeni" empty="Firmanın çalışma düzeniyle çalışıyor. Günleri farklıysa kendi düzenini ekleyin." />
      <PayrollStatusSection owner={{ companyId, employeeId: id }} />
      <WagesSection owner={{ companyId, employeeId: id }} />
      <PayRulesSection owner={{ companyId, employeeId: id }} title="Kişinin hesap kuralları" />
    </>
  );
}
