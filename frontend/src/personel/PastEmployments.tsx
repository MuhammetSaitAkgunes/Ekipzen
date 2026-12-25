import type { PastEmployment } from "../api/employees";
import { formatDate } from "../ui/dates";
import { Section } from "../ui/Section";
import { displayValue, fieldsNamed } from "./fields";

const jobFields = fieldsNamed(["jobTitle", "department", "occupationCode", "contractType", "workType"]);

/** Biten çalışma dönemleri. Yalnız okunur; süren dönem kartın "İş" bölümündedir. */
export const PastEmployments = ({ employments }: { employments: PastEmployment[] }) => (
  <Section title="Önceki çalışma dönemleri">
    <ul className="ez-files">
      {employments.map((employment) => (
        <li key={employment.id}>
          <h3>{formatDate(employment.hireDate)} - {formatDate(employment.terminationDate)}</h3>
          <dl className="ez-grid">
            {jobFields.map((field) => (
              <div key={field.name}>
                <dt>{field.label}</dt>
                <dd>{displayValue(field, employment) ?? <span className="ez-missing">Girilmedi</span>}</dd>
              </div>
            ))}
          </dl>
        </li>
      ))}
    </ul>
  </Section>
);
