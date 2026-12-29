import { Link, NavLink, Outlet, useLocation, useOutletContext, useParams } from "react-router";
import { ApiError } from "../api/client";
import { useMyProfile } from "../api/me";
import { useCompanies } from "../api/companies";
import { useSession } from "../auth/useSession";
import { AppBar } from "../firma/AppBar";
import { NoAccess } from "../firma/NoAccess";
import { parseId, paths } from "../paths";
import { Loaded } from "../ui/Loaded";

/** Çalışanın kendi sayfası. Telefonda tek elle kullanılsın diye menü ekranın altındadır. */
export function MyFrame() {
  const id = parseId(useParams().companyId);
  return id === null ? <NoAccess contact="firmanıza" /> : <Frame key={id} id={id} />;
}

function Frame({ id }: { id: number }) {
  const profile = useMyProfile(id);
  const companies = useCompanies().data ?? [];

  // Veri önceden okunmuş olsa da bakılır: giriş sayfa açıkken kapatılmış olabilir.
  if (profile.error instanceof ApiError && profile.error.status === 404) return <NoAccess contact="firmanıza" />;

  return (
    <div className="ez-page">
      <title>{`${profile.data?.companyName ?? "Firma"} · Ekipzen`}</title>
      <AppBar companyName={profile.data?.companyName} />
      <main className="ez-page__main ez-me">
        <Loaded query={profile}>{() => <Outlet context={id} />}</Loaded>
        <SecondStepOffer />
        {companies.length > 1 && <p className="ez-hint"><Link to={paths.home}>Firmalarım</Link></p>}
      </main>
      <nav className="ez-tabs" aria-label="Sayfalarım">
        <NavLink to={paths.myLeaves(id)} end>İzinlerim</NavLink>
        <NavLink to={paths.myDocuments(id)}>Belgelerim</NavLink>
        <NavLink to={paths.myPayslips(id)}>Bordrolarım</NavLink>
      </nav>
    </div>
  );
}

/** Çalışana isteğe bağlıdır; zorunlu olan hesap buraya zaten kurmadan gelemez. */
function SecondStepOffer() {
  const { pathname } = useLocation();
  if (useSession()?.user.twoFactorEnabled !== false) return null;
  return (
    <p className="ez-hint">
      Hesabınızı telefonunuzdaki bir kodla da koruyabilirsiniz. <Link to={paths.twoFactorSetup} state={{ from: pathname }}>İki adımlı girişi kur</Link>
    </p>
  );
}

/** Açık firmanın numarası. */
export const useMyCompanyId = () => useOutletContext<number>();
