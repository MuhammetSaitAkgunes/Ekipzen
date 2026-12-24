import { useState } from "react";
import { Link } from "react-router";
import { resetPassword } from "../api/auth";
import { clearSession, getSession } from "../api/session";
import { paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { AuthLayout } from "./AuthLayout";
import { NewPasswordForm } from "./NewPasswordForm";
import { useAccountLink } from "./useAccountLink";

export function ResetPasswordPage() {
  const link = useAccountLink();
  const [done, setDone] = useState(false);

  if (done) {
    return (
      <AuthLayout title="Parolanız yenilendi">
        <p className="ez-auth__text">Bütün cihazlardaki oturumlarınız kapandı. Yeni parolanız ve doğrulama kodunuzla girin.</p>
        <ButtonLink to={paths.login} size="lg" block>Giriş yap</ButtonLink>
      </AuthLayout>
    );
  }

  if (!link) {
    return (
      <AuthLayout title="Bağlantı okunamadı">
        <p className="ez-auth__text">
          E-postanızdaki bağlantıyı yeniden açın ya da <Link to={paths.forgotPassword}>yeni bağlantı isteyin</Link>.
        </p>
      </AuthLayout>
    );
  }

  const reset = async (password: string) => {
    await resetPassword(link.email, link.token, password);
    // Sunucu bu kişinin oturumlarını kapattı. Tarayıcıda başkası açıksa ona dokunulmaz.
    if (getSession()?.user.email.toLowerCase() === link.email.toLowerCase()) await clearSession();
    setDone(true);
  };

  return (
    <AuthLayout title="Yeni parola belirleyin">
      <NewPasswordForm email={link.email} field="NewPassword" submitLabel="Parolayı yenile" onSubmit={reset} />
      <p className="ez-auth__alt">Bağlantının süresi dolduysa <Link to={paths.forgotPassword}>yenisini isteyin</Link>.</p>
    </AuthLayout>
  );
}
