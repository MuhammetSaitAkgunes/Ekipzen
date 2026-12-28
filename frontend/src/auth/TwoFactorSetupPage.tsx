import { useState } from "react";
import { Link, Navigate, useLocation, useNavigate } from "react-router";
import { enableTwoFactor, logOut, startTwoFactorSetup, type TwoFactorSetup } from "../api/auth";
import { paths } from "../paths";
import { Button } from "../ui/Button";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { QrCode } from "../ui/QrCode";
import { AuthLayout } from "./AuthLayout";
import { CodeField, cleanCode } from "./CodeField";
import type { LoginState } from "./LoginPage";
import { useSession } from "./useSession";

const REQUIRED = "Firma verisine ulaşmak için bir kez kurmanız gerekir.";
const OPTIONAL = "İsteğe bağlı. Kurarsanız parolanızı bilen biri telefonunuz olmadan giremez; her girişte uygulamadaki kod sorulur.";

export function TwoFactorSetupPage() {
  const session = useSession();
  const state = useLocation().state as LoginState;
  const navigate = useNavigate();
  const [setup, setSetup] = useState<TwoFactorSetup>();
  // Anahtar sayfa açılınca değil düğmeyle istenir: ikinci sekme, ilkindeki kare kodu bozmasın.
  const start = useSubmit(async () => setSetup(await startTwoFactorSetup()));

  const back = state?.from ?? paths.home;
  if (session?.user.twoFactorEnabled) return <Navigate to={back} replace />;

  const optional = session?.user.twoFactorRequired === false;

  const leave = async () => {
    await logOut();
    await navigate(paths.login, { replace: true });
  };

  return (
    <AuthLayout
      title="İki adımlı girişi kurun"
      subtitle={optional ? OPTIONAL : REQUIRED}
    >
      {setup ? (
        <EnableForm setup={setup} />
      ) : (
        <>
          <ol className="ez-steps">
            <li>Telefonunuza bir doğrulama uygulaması yükleyin. Google Authenticator ve Microsoft Authenticator olur.</li>
            <li>Kurulumu başlatın, çıkan kare kodu uygulamayla okutun.</li>
            <li>Uygulamanın gösterdiği altı rakamı buraya yazın.</li>
          </ol>
          <FormError error={start.error} />
          <Button size="lg" block disabled={start.busy} onClick={() => void start.submit()}>Kurulumu başlat</Button>
        </>
      )}
      <p className="ez-auth__alt">
        {optional ? <Link to={back}>Şimdi değil</Link> : <button type="button" className="ez-link" onClick={() => void leave()}>Çıkış yap</button>}
      </p>
    </AuthLayout>
  );
}

function EnableForm({ setup }: { setup: TwoFactorSetup }) {
  const [password, setPassword] = useState("");
  const [code, setCode] = useState("");
  const { busy, error, submit } = useSubmit(() => enableTwoFactor(password, cleanCode(code)));

  return (
    <form className="ez-form" onSubmit={submit}>
      <div className="ez-setup-key">
        <QrCode text={setup.authenticatorUri} label="Doğrulama uygulamasıyla okutulacak kare kod" />
        <p>Kare kodu okutamıyorsanız uygulamaya bu anahtarı elle girin:</p>
        <code>{setup.sharedKey.match(/.{1,4}/g)?.join(" ")}</code>
      </div>
      <CodeField value={code} onChange={setCode} error={fieldError(error, "Code")} />
      <Field
        label="Parolanız"
        hint="Kurulumu yapanın siz olduğunuzu doğrular."
        error={fieldError(error, "Password")}
        type="password"
        autoComplete="current-password"
        required
        value={password}
        onChange={(event) => setPassword(event.target.value)}
      />
      <FormError error={error} shown={["Code", "Password"]} />
      <Button type="submit" size="lg" block disabled={busy}>{busy ? "Kaydediliyor…" : "Kurulumu tamamla"}</Button>
    </form>
  );
}
