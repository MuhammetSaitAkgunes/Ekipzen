import { useEmployeeCodes, useOccupationName, type EmployeeCard } from "../api/employees";
import { displayValue, nameCode, type CardField } from "./fields";

/** Kartın alanları okunurken; süren dönem de biten dönemler de böyle görünür. */
export function CardFields({ companyId, fields, card }: { companyId: number; fields: CardField[]; card: Partial<EmployeeCard> }) {
  const { data: codes } = useEmployeeCodes(companyId);
  return (
    <dl className="ez-grid">
      {fields.map((field) => (
        <div key={field.name}>
          <dt>{field.label}</dt>
          <dd>
            {field.occupation && card[field.name]
              ? <Occupation companyId={companyId} code={card[field.name]!} />
              : (displayValue(field, card, codes) ?? <span className="ez-missing">Girilmedi</span>)}
          </dd>
        </div>
      ))}
    </dl>
  );
}

const Occupation = ({ companyId, code }: { companyId: number; code: string }) => nameCode({ code, name: useOccupationName(companyId, code) });
