import type { ReactNode } from "react";
import { Button } from "./Button";
import { Empty } from "./Empty";

type Query<T> = { data: T | undefined; error: Error | null; isFetching: boolean; refetch: () => Promise<unknown> };

/** Sunucudan okunan veri: yükleniyor, okunamadı ya da çocukların çizdiği içerik. */
export function Loaded<T>({ query, children }: { query: Query<T>; children: (data: T) => ReactNode }) {
  if (query.data !== undefined) return children(query.data);
  if (!query.error) return <p className="ez-loading" role="status">Yükleniyor…</p>;

  return (
    <Empty
      title="Şu an ulaşılamıyor"
      actions={
        <Button icon="retry" disabled={query.isFetching} onClick={() => void query.refetch()}>
          {query.isFetching ? "Deneniyor…" : "Yeniden dene"}
        </Button>
      }
    >
      <p>{query.error.message}</p>
    </Empty>
  );
}
