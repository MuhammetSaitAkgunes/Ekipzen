import { Navigate } from "react-router";
import { useAllGaps } from "../api/documentGaps";
import { AppBar } from "../firma/AppBar";
import { paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { Loaded } from "../ui/Loaded";
import { GapList } from "./GapList";

/** Kişinin girebildiği bütün firmaların eksik belgeleri. */
export function AllGapsPage() {
  const query = useAllGaps();
  // Firması olmayana ne yapacağını Firmalarım ekranı söyler.
  if (query.data?.companies.length === 0) return <Navigate to={paths.home} replace />;

  return (
    <div className="ez-page">
      <title>Eksik belgeler · Ekipzen</title>
      <AppBar />
      <main className="ez-page__main">
        <div className="ez-head">
          <h1>Eksik belgeler</h1>
          <div className="ez-head__actions"><ButtonLink variant="secondary" to={paths.home}>Firmalarım</ButtonLink></div>
        </div>
        <Loaded query={query}>
          {(gaps) => <GapList gaps={gaps} showCompany outdated={query.isError} busy={query.isFetching} onRetry={() => void query.refetch()} />}
        </Loaded>
      </main>
    </div>
  );
}
