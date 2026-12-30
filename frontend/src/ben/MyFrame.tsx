import { NavLink, Outlet, useParams } from "react-router";
import { ApiError } from "../api/client";
import { useMyProfile } from "../api/me";
import { NoAccess } from "../firma/NoAccess";
import { parseId, paths } from "../paths";
import { Icon } from "../ui/Icon";
import { Loaded } from "../ui/Loaded";
import { MyPage } from "./MyPage";

/** Çalışanın kendi sayfası. Telefonda tek elle kullanılsın diye menü ekranın altındadır. */
export function MyFrame() {
  const id = parseId(useParams().companyId);
  return id === null ? <NoAccess contact="firmanıza" /> : <Frame key={id} id={id} />;
}

function Frame({ id }: { id: number }) {
  const profile = useMyProfile(id);

  // Veri önceden okunmuş olsa da bakılır: giriş sayfa açıkken kapatılmış olabilir.
  if (profile.error instanceof ApiError && profile.error.status === 404) return <NoAccess contact="firmanıza" />;

  return (
    <div className="ez-me">
      <title>{`${profile.data?.companyName ?? "Firma"} · Ekipzen`}</title>
      {profile.data ? <Outlet /> : <MyPage title="Sayfam" isForm><Loaded query={profile}>{() => null}</Loaded></MyPage>}
      <nav className="ez-tabs" aria-label="Sayfalarım">
        <NavLink to={paths.myLeaves(id)} end><span><Icon name="sun" size={22} /></span>İzinlerim</NavLink>
        <NavLink to={paths.myDocuments(id)}><span><Icon name="document" size={22} /></span>Belgelerim</NavLink>
        <NavLink to={paths.myPayslips(id)}><span><Icon name="pay" size={22} /></span>Bordrolarım</NavLink>
      </nav>
    </div>
  );
}

/** Açık firmanın numarası; çerçeve okunamayan adresi içeri almaz. */
export const useMyCompanyId = () => parseId(useParams().companyId)!;
