import { useEmployeeCodes, useOccupationName, type EmployeeCard } from "../api/employees";
import { Facts } from "../ui/Facts";
import { displayValue, nameCode, type CardField } from "./fields";

/** Kartın alanları okunurken; süren dönem de biten dönemler de böyle görünür. */
export function CardFields({ companyId, fields, card }: { companyId: number; fields: CardField[]; card: Partial<EmployeeCard> }) {
  const { data: codes } = useEmployeeCodes(companyId);
  const valueOf = (field: CardField) =>
    field.occupation && card[field.name] ? <Occupation companyId={companyId} code={card[field.name]!} /> : (displayValue(field, card, codes) ?? "Girilmedi");
  return <Facts facts={fields.map((field) => ({ icon: field.icon, name: field.label, value: valueOf(field) }))} />;
}

const Occupation = ({ companyId, code }: { companyId: number; code: string }) => nameCode({ code, name: useOccupationName(companyId, code) });
