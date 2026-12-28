import type { ApiError } from "../api/client";
import type { DocumentChoice, DocumentDetails } from "../api/documents";
import { Field, SelectField } from "../ui/Field";
import { fieldError } from "../ui/form";

const MAX_DESCRIPTION = 200;

/** Bu kutuların altında gösterilen hatalar. */
export const detailErrors = ["Document.Type", "Document.ExpiresOn", "Document.Description"];

type ChoiceGroup = { code: string; name: string; types: DocumentChoice[] };

export const findType = (categories: ChoiceGroup[], code: string): DocumentChoice | undefined =>
  categories.flatMap((category) => category.types).find((type) => type.code === code);

type Props = {
  categories: ChoiceGroup[];
  details: DocumentDetails;
  error: ApiError | undefined;
  onChange: (details: DocumentDetails) => void;
};

/** Yükleme ve düzeltmenin ortak kutuları. */
export function DetailFields({ categories, details, error, onChange }: Props) {
  const selectType = (type: string) =>
    // Süresi olmayan türde kutu görünmez; önceden yazılmış tarih gizlice gitmemeli.
    onChange({ ...details, type, expiresOn: findType(categories, type)?.hasExpiry ? details.expiresOn : null });

  return (
    <>
      <SelectField label="Belge türü" required value={details.type} error={fieldError(error, "Document.Type")} onChange={(event) => selectType(event.target.value)}>
        <option value="">Seçin</option>
        {categories.map((category) => (
          <optgroup key={category.code} label={category.name}>
            {category.types.map((type) => <option key={type.code} value={type.code}>{type.name}</option>)}
          </optgroup>
        ))}
      </SelectField>
      {(findType(categories, details.type)?.hasExpiry || details.expiresOn) && (
        <Field label="Son tarih" type="date" hint="Süresi yoksa boş bırakın." value={details.expiresOn ?? ""} error={fieldError(error, "Document.ExpiresOn")} onChange={(event) => onChange({ ...details, expiresOn: event.target.value || null })} />
      )}
      <Field label="Açıklama" maxLength={MAX_DESCRIPTION} autoComplete="off" hint="İsteğe bağlı." value={details.description ?? ""} error={fieldError(error, "Document.Description")} onChange={(event) => onChange({ ...details, description: event.target.value || null })} />
    </>
  );
}
