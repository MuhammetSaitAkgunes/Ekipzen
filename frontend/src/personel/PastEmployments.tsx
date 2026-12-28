import type { PastEmployment } from "../api/employees";
import { formatDate } from "../ui/dates";
import { Section } from "../ui/Section";
import { CardFields } from "./CardFields";
import { fieldsNamed } from "./fields";

const jobFields = fieldsNamed(["terminationReason", "jobTitle", "department", "occupationCode", "contractType", "workType"]);

/** Biten çalışma dönemleri. Yalnız okunur; süren dönem kartın "İş" bölümündedir. */
export const PastEmployments = ({ companyId, employments }: { companyId: number; employments: PastEmployment[] }) => (
  <Section title="Önceki çalışma dönemleri">
    <ul className="ez-files">
      {employments.map((employment) => (
        <li key={employment.id}>
          <h3>{formatDate(employment.hireDate)} - {formatDate(employment.terminationDate)}</h3>
          <CardFields companyId={companyId} fields={jobFields} card={employment} />
        </li>
      ))}
    </ul>
  </Section>
);
