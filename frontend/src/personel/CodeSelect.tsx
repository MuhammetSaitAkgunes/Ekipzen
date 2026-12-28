import type { UseQueryResult } from "@tanstack/react-query";
import type { EmployeeCodes } from "../api/employees";
import { SelectField } from "../ui/Field";
import { nameCode } from "./fields";

type Props = {
  label: string;
  value: string;
  query: UseQueryResult<EmployeeCodes>;
  list: keyof EmployeeCodes;
  hint?: string;
  error?: string;
  onChange: (code: string) => void;
};

/** Resmî listeden kod seçimi. Liste okunamasa da kayıtlı kod seçili kalır; form onu silmeden kaydedilebilir. */
export function CodeSelect({ label, value, query, list, hint, error, onChange }: Props) {
  const codes = query.data?.[list] ?? [];
  const isUnlisted = value !== "" && !codes.some(({ code }) => code === value);
  return (
    <SelectField
      label={label}
      hint={query.isError ? "Liste okunamadı. Sayfayı yenileyip yeniden deneyin." : hint}
      error={error}
      value={value}
      autoComplete="off"
      onChange={(event) => onChange(event.target.value)}
    >
      <option value="">Seçilmedi</option>
      {isUnlisted && <option value={value}>{value}</option>}
      {codes.map((item) => <option key={item.code} value={item.code}>{nameCode(item)}</option>)}
    </SelectField>
  );
}
