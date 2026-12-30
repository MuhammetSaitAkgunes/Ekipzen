import type { ReactNode } from "react";
import { Link, useLocation } from "react-router";
import { useCompanies } from "../api/companies";
import { useMyProfile } from "../api/me";
import { useSession } from "../auth/useSession";
import { useLeave } from "../firma/useLeave";
import { paths } from "../paths";
import { Button } from "../ui/Button";
import { Hills } from "../ui/Drawings";
import { Icon } from "../ui/Icon";
import { Logo } from "../ui/Logo";
import { useMyCompanyId } from "./MyFrame";

type Props = {
  title: string;
  /** Koyu alandaki asıl bilgi. Varsa başlığı yalnız ekran okuyucu söyler, bilginin kendisi başlıktır. */
  top?: ReactNode;
  /** Form gibi tek işlik ya da daha okunmamış sayfa: öneriler ve öteki bağlantılar araya girmez. */
  isForm?: boolean;
  children: ReactNode;
};

/** Çalışanın bir ekranı: üstte firması ve durumu, altta yapabilecekleri. */
export const MyPage = ({ title, top, isForm = false, children }: Props) => (
  <>
    <header className={top ? "ez-me__top" : "ez-me__top ez-me__top--low"}>
      <TopLine />
      <h1 className={top ? "ez-sr" : undefined}>{title}</h1>
      {top}
      {top && <span className="ez-me__scene"><Hills /></span>}
    </header>
    <main className={top ? "ez-me__main" : "ez-me__main ez-me__main--card"}>
      {children}
      {!isForm && <SecondStepOffer />}
      {!isForm && <OtherCompanies />}
    </main>
  </>
);

function TopLine() {
  const profile = useMyProfile(useMyCompanyId()).data;
  const leave = useLeave();
  return (
    <div className="ez-me__line">
      <Link to={paths.home}><Logo /></Link>
      <p>{profile?.companyName}</p>
      <Button variant="night" icon="logout" aria-label="Çıkış yap" title="Çıkış yap" onClick={() => void leave()} />
    </div>
  );
}

const Tip = ({ to, from, icon, children }: { to: string; from?: string; icon: "shield" | "company"; children: ReactNode }) => (
  <Link className="ez-tip" to={to} state={from ? { from } : undefined}><Icon name={icon} size={26} /><span>{children}</span><Icon name="right" /></Link>
);

/** Çalışana isteğe bağlıdır; zorunlu olan hesap buraya zaten kurmadan gelemez. */
function SecondStepOffer() {
  const { pathname } = useLocation();
  if (useSession()?.user.twoFactorEnabled !== false) return null;
  return <Tip to={paths.twoFactorSetup} from={pathname} icon="shield">Girişi kodla koru<span className="ez-sr">: iki adımlı girişi kur</span></Tip>;
}

function OtherCompanies() {
  const companies = useCompanies().data ?? [];
  return companies.length > 1 ? <Tip to={paths.home} icon="company">Firmalarım</Tip> : null;
}
