import { useState } from "react";
import { Link } from "react-router";
import { requestPasswordReset } from "../api/auth";
import { paths } from "../paths";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { Notice } from "../ui/Notice";
import { AuthLayout } from "./AuthLayout";

export function ForgotPasswordPage() {
  const [email, setEmail] = useState("");
  const [sent, setSent] = useState(false);
  const { busy, error, submit } = useSubmit(async () => {
    await requestPasswordReset(email);
    setSent(true);
  });

  return (
    <AuthLayout title="Parolamı unuttum" subtitle="Yeni parola belirleme bağlantısı gönderelim.">
      {sent ? (
        <Notice role="status">
          <p>Hesabınız varsa birkaç dakika içinde bağlantı gelir. Beş dakika içinde yeniden istemek yeni e-posta göndermez.</p>
        </Notice>
      ) : (
        <form className="ez-form" onSubmit={submit}>
          <Field label="E-posta" error={fieldError(error, "Email")} type="email" autoComplete="username" required value={email} onChange={(event) => setEmail(event.target.value)} />
          <FormError error={error} shown={["Email"]} />
          <Button type="submit" size="lg" block disabled={busy}>{busy ? "Gönderiliyor…" : "Bağlantı gönder"}</Button>
        </form>
      )}
      <p className="ez-auth__alt"><Link to={paths.login}>Giriş ekranına dön</Link></p>
    </AuthLayout>
  );
}
