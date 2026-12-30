import { useId, type ButtonHTMLAttributes, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes } from "react";
import { Folder } from "./Drawings";
import { Icon } from "./Icon";

/** @property optional Etiketin yanında "isteğe bağlı" yazar. */
type Described = { label: string; hint?: string; error?: string; optional?: boolean };
type FieldProps = Described & Omit<InputHTMLAttributes<HTMLInputElement>, "id">;
type SelectProps = Described & Omit<SelectHTMLAttributes<HTMLSelectElement>, "id">;
type ButtonProps = Described & Omit<ButtonHTMLAttributes<HTMLButtonElement>, "id">;
type Control = { id: string; "aria-describedby": string | undefined; "aria-invalid": true | undefined };

/** Sınır yazılmazsa tarayıcı altı haneli yıl da alır; sunucu onu okuyamaz. */
const LAST_DATE = "9999-12-31";

/** Etiketi, açıklaması ve hatası ekran okuyucuya bağlı giriş kutusu. */
export function Field({ label, hint, error, optional, ...input }: FieldProps) {
  return (
    <Labelled label={label} hint={hint} error={error} optional={optional}>
      {(control) => <input className="ez-input" max={input.type === "date" ? LAST_DATE : undefined} {...input} {...control} />}
    </Labelled>
  );
}

/** Seçenekleri `option` olarak alan aynı kutu. */
export function SelectField({ label, hint, error, optional, children, ...select }: SelectProps) {
  return (
    <Labelled label={label} hint={hint} error={error} optional={optional}>
      {(control) => <select className="ez-input" {...select} {...control}>{children}</select>}
    </Labelled>
  );
}

/** Dosyanın bırakıldığı ya da basınca seçildiği alan. @param chosen Seçilen dosyanın adı. */
export function FileField({ label, hint, error, chosen, ...input }: Omit<FieldProps, "type"> & { chosen: string | undefined }) {
  return (
    <Labelled label={label} hint={hint} error={error}>
      {(control) => (
        <div className={error ? "ez-drop ez-drop--error" : "ez-drop"}>
          <Folder />
          <span>{chosen ?? "Dosyayı bırakın ya da seçin"}</span>
          <input type="file" {...input} {...control} />
        </div>
      )}
    </Labelled>
  );
}

/** Değeri yazılmayan, basınca açılan pencerede seçilen kutu. İçindeki yazı, seçili değerdir. */
export function ButtonField({ label, hint, error, optional, children, ...button }: ButtonProps) {
  return (
    <Labelled label={label} hint={hint} error={error} optional={optional}>
      {(control) => (
        // Düğmenin adı etiketinden gelseydi ekran okuyucu seçili değeri söylemezdi.
        <button type="button" className="ez-input ez-input--button" aria-haspopup="dialog" {...button} {...control} aria-labelledby={`${control.id}-label ${control.id}`}>
          {children}
        </button>
      )}
    </Labelled>
  );
}

function Labelled({ label, hint, error, optional, children }: Described & { children: (control: Control) => ReactNode }) {
  const id = useId();
  const hintId = `${id}-hint`;
  const errorId = `${id}-error`;
  const optionalId = `${id}-optional`;
  const describedBy = [optional && optionalId, hint && hintId, error && errorId].filter(Boolean).join(" ") || undefined;

  return (
    <div className={error ? "ez-field ez-field--error" : "ez-field"}>
      <div className="ez-field__label">
        <label id={`${id}-label`} htmlFor={id}>{label}</label>
        {optional && <small id={optionalId}>isteğe bağlı</small>}
      </div>
      {children({ id, "aria-describedby": describedBy, "aria-invalid": error ? true : undefined })}
      {hint && <p id={hintId} className="ez-field__hint">{hint}</p>}
      {error && <p id={errorId} className="ez-field__error" role="alert"><Icon name="alert" size={18} /><span>{error}</span></p>}
    </div>
  );
}
