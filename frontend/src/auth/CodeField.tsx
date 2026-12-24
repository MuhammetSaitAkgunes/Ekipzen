import { Field } from "../ui/Field";

/** Uygulamalar kodu "123 456" diye gösterir; sunucu yalnız altı rakam kabul eder. */
export const cleanCode = (typed: string) => typed.replace(/\s/g, "");

type CodeFieldProps = {
  value: string;
  onChange: (value: string) => void;
  error?: string;
  /** Ekranda ondan başka doldurulacak kutu yoksa. */
  focused?: boolean;
};

export function CodeField({ value, onChange, error, focused }: CodeFieldProps) {
  return (
    <Field
      label="Doğrulama kodu"
      hint="Telefonunuzdaki doğrulama uygulamasının gösterdiği altı rakam."
      error={error}
      inputMode="numeric"
      autoComplete="one-time-code"
      pattern="\s*(\d\s*){6}"
      title="Altı rakam"
      required
      // oxlint-disable-next-line jsx-a11y/no-autofocus -- Parola adımı ekrandan kalkınca odak boşa düşmesin.
      autoFocus={focused}
      value={value}
      onChange={(event) => onChange(event.target.value)}
    />
  );
}
