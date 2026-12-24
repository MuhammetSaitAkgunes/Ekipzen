import { Link, useNavigate } from "react-router";
import { logOut } from "../api/auth";
import { useSession } from "../auth/useSession";
import { paths } from "../paths";
import { Button } from "../ui/Button";
import { Logo } from "../ui/Logo";

/** Üst çubuk. @param companyName Açık firma; firma ekranlarında her zaman görünür. */
export function AppBar({ companyName }: { companyName?: string }) {
  const user = useSession()?.user;
  const navigate = useNavigate();

  const leave = async () => {
    await logOut();
    // Kapının eklediği "kaldığın yer" bilgisini siler; sıradaki kişi başkası olabilir.
    await navigate(paths.login, { replace: true });
  };

  return (
    <header className="ez-bar">
      <Link to={paths.home} className="ez-bar__home"><Logo /></Link>
      {companyName && <p className="ez-bar__company">{companyName}</p>}
      <div className="ez-bar__user">
        <span title={user?.email}>{user?.name}</span>
        <Button variant="secondary" onClick={() => void leave()}>Çıkış yap</Button>
      </div>
    </header>
  );
}
