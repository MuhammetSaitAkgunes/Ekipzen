import { useId, type InputHTMLAttributes } from "react";

type FieldProps = { label: string; hint?: string; error?: string } & Omit<InputHTMLAttributes<HTMLInputElement>, "id">;

/** Etiketi, açıklaması ve hatası ekran okuyucuya bağlı giriş kutusu. */
export function Field({ label, hint, error, ...input }: FieldProps) {
  const id = useId();
  const hintId = `${id}-hint`;
  const errorId = `${id}-error`;
  const describedBy = [hint && hintId, error && errorId].filter(Boolean).join(" ") || undefined;

  return (
    <div className={error ? "ez-field ez-field--error" : "ez-field"}>
      <label className="ez-field__label" htmlFor={id}>{label}</label>
      <input className="ez-input" {...input} id={id} aria-describedby={describedBy} aria-invalid={error ? true : undefined} />
      {hint && <p id={hintId} className="ez-field__hint">{hint}</p>}
      {error && <p id={errorId} className="ez-field__error" role="alert">{error}</p>}
    </div>
  );
}
