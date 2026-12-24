import { useState } from "react";
import { ApiError } from "../api/client";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";

type Props = {
  email: string;
  /** Sunucunun parola hatasını yazdığı alan. */
  field: "Password" | "NewPassword";
  submitLabel: string;
  onSubmit: (password: string) => Promise<void>;
};

/** Davette ilk, sıfırlamada yeni parola. Parola kurallarını sunucu denetler, burada yalnız yazılır. */
export function NewPasswordForm({ email, field, submitLabel, onSubmit }: Props) {
  const [password, setPassword] = useState("");
  const [repeat, setRepeat] = useState("");

  const { busy, error, submit } = useSubmit(async () => {
    if (password !== repeat) throw new ApiError(0, "", { errors: { Repeat: ["Parolalar aynı değil."] } });
    await onSubmit(password);
  });

  return (
    <form className="ez-form" onSubmit={submit}>
      <Field label="E-posta" type="email" autoComplete="username" readOnly value={email} />
      <Field
        label="Yeni parola"
        hint="En az 12 karakter; büyük harf, küçük harf ve rakam içermeli."
        error={fieldError(error, field)}
        type="password"
        autoComplete="new-password"
        required
        value={password}
        onChange={(event) => setPassword(event.target.value)}
      />
      <Field
        label="Yeni parola (tekrar)"
        error={fieldError(error, "Repeat")}
        type="password"
        autoComplete="new-password"
        required
        value={repeat}
        onChange={(event) => setRepeat(event.target.value)}
      />
      <FormError error={error} shown={[field, "Repeat"]} />
      <Button type="submit" size="lg" block disabled={busy}>{busy ? "Kaydediliyor…" : submitLabel}</Button>
    </form>
  );
}
