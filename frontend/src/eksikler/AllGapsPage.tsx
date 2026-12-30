import { Navigate } from "react-router";
import { useAllGaps } from "../api/documentGaps";
import { OfficePage } from "../firma/OfficePage";
import { paths } from "../paths";
import { Loaded } from "../ui/Loaded";
import { GapHero } from "./GapHero";
import { GapList } from "./GapList";

/** Kişinin girebildiği bütün firmaların eksik belgeleri. */
export function AllGapsPage() {
  const query = useAllGaps();
  // Firması olmayana ne yapacağını Firmalarım ekranı söyler.
  if (query.data?.companies.length === 0) return <Navigate to={paths.home} replace />;

  return (
    <OfficePage title="Eksik belgeler">
      <GapHero companies={query.data?.companies} />
      <Loaded query={query}>
        {(gaps) => <GapList gaps={gaps} showCompany outdated={query.isError} busy={query.isFetching} onRetry={() => void query.refetch()} />}
      </Loaded>
    </OfficePage>
  );
}
