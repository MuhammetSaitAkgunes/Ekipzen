import { useQueryClient, type UseQueryResult } from "@tanstack/react-query";
import { useEffect, useRef, useState, type ReactNode } from "react";
import { Link, useNavigate } from "react-router";
import { ApiError, isOutcomeUnknown } from "../api/client";
import { forgetEmployee, rememberEmployee, useEmployeeCodes, type Employee, type EmployeeCard, type EmployeeCodes } from "../api/employees";
import { paths } from "../paths";
import { Button, ButtonLink } from "../ui/Button";
import { Field, SelectField } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { Notice } from "../ui/Notice";
import { CodeSelect } from "./CodeSelect";
import { OccupationField } from "./OccupationField";
import { cardSections, serverField, type CardField } from "./fields";

type Values = Record<keyof EmployeeCard, string>;

const allFields = cardSections.flatMap((section) => section.fields);

const toValues = (card?: EmployeeCard) =>
  Object.fromEntries(allFields.map(({ name }) => [name, card?.[name] ?? ""])) as Values;

const toCard = (values: Values) =>
  Object.fromEntries(allFields.map(({ name }) => [name, values[name].trim() || null])) as EmployeeCard;

type Props = {
  companyId: number;
  initial?: EmployeeCard;
  cancelTo: string;
  save: (card: EmployeeCard) => Promise<Employee>;
  /** @param card Kaydedilemeyen kart. */
  onError?: (error: ApiError, card: EmployeeCard) => void;
  /** Kaydet düğmesinin üstünde. */
  children?: ReactNode;
};

/** Ekleme, düzeltme ve yeniden işe almanın ortak formu. Kuralları sunucu denetler; hatalar kutuların altında görünür. */
export function EmployeeForm({ companyId, initial, cancelTo, save, onError, children }: Props) {
  const [values, setValues] = useState(() => toValues(initial));
  const form = useRef<HTMLFormElement>(null);
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const codes = useEmployeeCodes(companyId);

  const { busy, error, submit } = useSubmit(async () => {
    const card = toCard(values);
    try {
      const saved = await save(card);
      rememberEmployee(queryClient, companyId, saved);
      await navigate(paths.employee(companyId, saved.id), { replace: true, state: { saved: true } });
    } catch (cause) {
      if (cause instanceof ApiError) {
        if (cause.recordId) forgetEmployee(queryClient, companyId, cause.recordId);
        onError?.(cause, card);
      }
      throw cause;
    }
  });

  // Form uzundur; hatalı kutu ekranın dışında kalabilir.
  useEffect(() => {
    if (error) form.current?.querySelector<HTMLElement>("[aria-invalid]")?.focus();
  }, [error]);

  const set = (name: keyof EmployeeCard, value: string) => setValues((current) => ({ ...current, [name]: value }));

  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      {cardSections.map((section) => (
        <fieldset key={section.title} className="ez-section">
          <legend>{section.title}</legend>
          <div className="ez-grid">
            {section.fields.map((field) => (
              <CardInput key={field.name} companyId={companyId} field={field} codes={codes} value={values[field.name]} error={fieldError(error, serverField(field.name))} onChange={(value) => set(field.name, value)} />
            ))}
          </div>
        </fieldset>
      ))}
      <SaveError companyId={companyId} error={error} />
      {children}
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Kaydediliyor…" : "Kaydet"}</Button>
        <ButtonLink variant="quiet" to={cancelTo}>Vazgeç</ButtonLink>
      </div>
    </form>
  );
}

type InputProps = { companyId: number; field: CardField; codes: UseQueryResult<EmployeeCodes>; value: string; error?: string; onChange: (value: string) => void };

function CardInput({ companyId, field, codes, value, error, onChange }: InputProps) {
  const { label, hint, required, type = "text", inputMode, options, legacy } = field;
  // Tarayıcı bu bilgileri başka birinin formuna önermemeli.
  const shared = { label, hint, error, required, value, autoComplete: "off" };
  if (field.codes) return <CodeSelect label={label} hint={hint} error={error} value={value} query={codes} list={field.codes} onChange={onChange} />;
  if (field.occupation) return <OccupationField companyId={companyId} label={label} hint={hint} error={error} value={value} onChange={onChange} />;
  if (!options) return <Field {...shared} type={type} inputMode={inputMode} onChange={(event) => onChange(event.target.value)} />;

  return (
    <SelectField {...shared} onChange={(event) => onChange(event.target.value)}>
      <option value="">Seçilmedi</option>
      {Object.entries(options).filter(([key]) => key === value || !legacy?.includes(key)).map(([key, text]) => <option key={key} value={key}>{text}</option>)}
    </SelectField>
  );
}

function SaveError({ companyId, error }: { companyId: number; error: ApiError | undefined }) {
  if (!error) return null;
  if (error.recordId) {
    return (
      <Notice tone="danger" role="alert">
        <p>{error.message} <Link to={paths.employee(companyId, error.recordId)}>Kartı aç</Link></p>
      </Notice>
    );
  }
  if (isOutcomeUnknown(error)) {
    return (
      <Notice tone="danger" role="alert">
        <p>{error.message} Kaydın yazılıp yazılmadığı belli değil. Bilgileri değiştirmeden yeniden Kaydet'e basın; ikinci bir kayıt oluşmaz.</p>
      </Notice>
    );
  }
  return <FormError error={error} shown={allFields.map(({ name }) => serverField(name))} />;
}
