import { useCompanyGaps } from "../api/documentGaps";
import { useOpenCompany } from "../firma/CompanyFrame";
import { Loaded } from "../ui/Loaded";
import { GapHero } from "./GapHero";
import { GapList } from "./GapList";

/** Açık firmanın eksik belgeleri. */
export function CompanyGapsPage() {
  const { id, name } = useOpenCompany();
  const query = useCompanyGaps(id);
  const companies = query.data && [{ id, name, available: true, employees: query.data.employees }];

  return (
    <>
      <GapHero companies={companies} />
      <Loaded query={query}>
        {({ types }) => <GapList gaps={{ types, companies: companies! }} outdated={query.isError} busy={query.isFetching} onRetry={() => void query.refetch()} />}
      </Loaded>
    </>
  );
}
