import type { Employee, EmployeeCard } from "../api/employees";
import { paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { Icon } from "../ui/Icon";
import { Section } from "../ui/Section";
import { CardFields } from "./CardFields";
import { countBlanks, fieldsNamed } from "./fields";

const contactFields = fieldsNamed(["phone", "email", "emergencyContactName", "emergencyContactPhone", "hireDate", "terminationDate", "terminationReason"]);
const recordFields = fieldsNamed(["nationalId", "birthDate", "gender", "educationLevel", "department", "occupationCode", "contractType", "workType", "iban", "bankName", "bankBranch", "bankAccountNumber", "insuranceNumber", "address"]);

/** Kişinin yazılmış bilgileri: sık bakılanlar açık, kimlik ve banka kapalı durur. Boş olanlar yer tutmaz, sayılır. */
export function CardDetails({ companyId, employee: { id, employee: card } }: { companyId: number; employee: Employee }) {
  const isWritten = ({ name }: { name: keyof EmployeeCard }) => Boolean(card[name]);
  const contacts = contactFields.filter(isWritten);
  const records = recordFields.filter(isWritten);
  const blanks = countBlanks(card);
  return (
    <Section title="Bilgiler">
      <CardFields companyId={companyId} fields={contacts} card={card} />
      {records.length > 0 && (
        <details className="ez-fold">
          <summary><Icon name="idCard" />Kimlik, SGK ve banka<Icon name="right" size={18} /></summary>
          <CardFields companyId={companyId} fields={records} card={card} />
        </details>
      )}
      {blanks > 0 && <ButtonLink variant="soft" icon="edit" to={paths.editEmployee(companyId, id)}>{blanks} boş bilgiyi tamamla</ButtonLink>}
    </Section>
  );
}
