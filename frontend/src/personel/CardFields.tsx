import { useEmployeeCodes, type EmployeeCard } from "../api/employees";
import { displayValue, type CardField } from "./fields";

/** Kartın alanları okunurken; süren dönem de biten dönemler de böyle görünür. */
export function CardFields({ companyId, fields, card }: { companyId: number; fields: CardField[]; card: Partial<EmployeeCard> }) {
  const { data: codes } = useEmployeeCodes(companyId);
  return (
    <dl className="ez-grid">
      {fields.map((field) => (
        <div key={field.name}>
          <dt>{field.label}</dt>
          <dd>{displayValue(field, card, codes) ?? <span className="ez-missing">Girilmedi</span>}</dd>
        </div>
      ))}
    </dl>
  );
}
