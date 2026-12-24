import { useState } from "react";
import { Link, Navigate, useLocation } from "react-router";
import { ApiError } from "../api/client";
import { logIn } from "../api/auth";
import { paths } from "../paths";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, useSubmit } from "../ui/form";
import { AuthLayout } from "./AuthLayout";
import { CodeField, cleanCode } from "./CodeField";
import { useSession } from "./useSession";

export type LoginState = { from?: string; notice?: string } | null;

export function LoginPage() {
  const session = useSession();
  const state = useLocation().state as LoginState;
  const [email, setEmail] = useState("");
  // Giriş isteği kodla yineleneceği için parola kod adımında bellekte kalır, başka yere yazılmaz.
  const [password, setPassword] = useState("");
  const [code, setCode] = useState("");
  const [step, setStep] = useState<"password" | "code">("password");

  const { busy, error, submit, clearError } = useSubmit(async () => {
    try {
      await logIn(email, password, step === "code" ? cleanCode(code) : undefined);
    } catch (cause) {
      if (cause instanceof ApiError && cause.code === "two_factor_required") return setStep("code");
      setCode("");
      throw cause;
    }
  });

  const startOver = () => {
    setStep("password");
    setPassword("");
    setCode("");
    clearError();
  };

  if (session) return <Navigate to={state?.from ?? paths.home} replace />;

  if (step === "code") {
    return (
      <AuthLayout title="Doğrulama kodu" subtitle={email}>
        <form className="ez-form" onSubmit={submit}>
          <CodeField focused value={code} onChange={setCode} />
          <FormError error={error} />
          <Button type="submit" size="lg" block disabled={busy}>{busy ? "Giriş yapılıyor…" : "Giriş yap"}</Button>
        </form>
        <p className="ez-auth__alt">
          <button type="button" className="ez-link" disabled={busy} onClick={startOver}>Başka bir hesapla gir</button>
        </p>
        <p className="ez-auth__alt">Telefonunuzu kaybettiyseniz sıfırlama için Ekipzen'e başvurun.</p>
      </AuthLayout>
    );
  }

  return (
    <AuthLayout title="Giriş yap" subtitle="E-posta adresiniz ve parolanızla devam edin.">
      {state?.notice && <p className="ez-notice" role="status">{state.notice}</p>}
      <form className="ez-form" onSubmit={submit}>
        <Field label="E-posta" type="email" autoComplete="username" required value={email} onChange={(event) => setEmail(event.target.value)} />
        <Field label="Parola" type="password" autoComplete="current-password" required value={password} onChange={(event) => setPassword(event.target.value)} />
        <FormError error={error} />
        <Button type="submit" size="lg" block disabled={busy}>{busy ? "Giriş yapılıyor…" : "Devam et"}</Button>
      </form>
      <p className="ez-auth__alt"><Link to={paths.forgotPassword}>Parolamı unuttum</Link></p>
      <p className="ez-auth__alt">Hesaplar davetle açılır. Davet e-postanızdaki bağlantıyla parolanızı belirleyebilirsiniz.</p>
    </AuthLayout>
  );
}
