import { useState } from "react";
import { useOccupationName } from "../api/employees";
import { ButtonField } from "../ui/Field";
import { nameCode } from "./fields";
import { OccupationPicker } from "./OccupationPicker";

type Props = {
  companyId: number;
  label: string;
  value: string;
  hint?: string;
  error?: string;
  onChange: (code: string) => void;
};

/** SGK meslek kodu. Kayıtta yalnız kod durur; adı okunamasa ya da kod listede olmasa da form onu değiştirmeden kaydeder. */
export function OccupationField({ companyId, label, value, hint, error, onChange }: Props) {
  const [isOpen, setIsOpen] = useState(false);
  const name = useOccupationName(companyId, value);

  return (
    <div className="ez-picked">
      <ButtonField label={label} hint={hint} error={error} onClick={() => setIsOpen(true)}>
        {value ? nameCode({ code: value, name }) : "Seçilmedi"}
      </ButtonField>
      {value && <button type="button" className="ez-link" aria-label={`Seçimi kaldır: ${label}`} onClick={() => onChange("")}>Seçimi kaldır</button>}
      {isOpen && <OccupationPicker companyId={companyId} onPick={onChange} onClose={() => setIsOpen(false)} />}
    </div>
  );
}
