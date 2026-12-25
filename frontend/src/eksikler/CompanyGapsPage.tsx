import { useCompanyGaps } from "../api/documentGaps";
import { useOpenCompany } from "../firma/CompanyFrame";
import { Loaded } from "../ui/Loaded";
import { GapList } from "./GapList";

/** Açık firmanın eksik belgeleri. */
export function CompanyGapsPage() {
  const { id, name } = useOpenCompany();
  const query = useCompanyGaps(id);

  return (
    <>
      <h1>Eksik belgeler</h1>
      <Loaded query={query}>
        {({ types, employees }) => (
          <GapList gaps={{ types, companies: [{ id, name, available: true, employees }] }} outdated={query.isError} busy={query.isFetching} onRetry={() => void query.refetch()} />
        )}
      </Loaded>
    </>
  );
}
