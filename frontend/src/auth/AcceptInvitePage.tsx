import { Link, useNavigate } from "react-router";
import { acceptInvite, logIn } from "../api/auth";
import { paths } from "../paths";
import { AuthLayout } from "./AuthLayout";
import type { LoginState } from "./LoginPage";
import { NewPasswordForm } from "./NewPasswordForm";
import { useAccountLink } from "./useAccountLink";

export function AcceptInvitePage() {
  const link = useAccountLink();
  const navigate = useNavigate();

  if (!link) {
    return (
      <AuthLayout title="Davet bağlantısı okunamadı">
        <p className="ez-auth__text">
          Davet e-postanızdaki bağlantıyı yeniden açın. Sayfayı yenilediyseniz de aynısını yapın: bağlantı güvenlik için
          adres çubuğundan silinir.
        </p>
        <p className="ez-auth__alt">Parolanızı daha önce belirlediyseniz <Link to={paths.login}>giriş yapın</Link>.</p>
      </AuthLayout>
    );
  }

  const accept = async (password: string) => {
    await acceptInvite(link.email, link.token, password);
    try {
      await logIn(link.email, password);
    } catch {
      // Davet kullanıldı, bu form ikinci kez gönderilemez.
      const state: LoginState = { notice: "Parolanız belirlendi. Şimdi giriş yapabilirsiniz." };
      return void navigate(paths.login, { replace: true, state });
    }
    await navigate(paths.home, { replace: true });
  };

  return (
    <AuthLayout title="Hesabınızı açın" subtitle="Ekipzen'e girerken kullanacağınız parolayı belirleyin.">
      <NewPasswordForm email={link.email} field="Password" submitLabel="Parolayı belirle" onSubmit={accept} />
      <p className="ez-auth__alt">Parolanızı daha önce belirlediyseniz <Link to={paths.login}>giriş yapın</Link>.</p>
    </AuthLayout>
  );
}
