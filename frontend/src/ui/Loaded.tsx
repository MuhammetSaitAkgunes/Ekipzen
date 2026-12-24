import type { ReactNode } from "react";
import { Button } from "./Button";
import { Message } from "./Message";

type Query<T> = { data: T | undefined; error: Error | null; isFetching: boolean; refetch: () => Promise<unknown> };

/** Sunucudan okunan veri: yükleniyor, okunamadı ya da çocukların çizdiği içerik. */
export function Loaded<T>({ query, children }: { query: Query<T>; children: (data: T) => ReactNode }) {
  if (query.data !== undefined) return children(query.data);
  if (!query.error) return <p className="ez-loading" role="status">Yükleniyor…</p>;

  return (
    <Message
      title="Şu an ulaşılamıyor"
      actions={
        <Button disabled={query.isFetching} onClick={() => void query.refetch()}>
          {query.isFetching ? "Deneniyor…" : "Yeniden dene"}
        </Button>
      }
    >
      <p>{query.error.message}</p>
    </Message>
  );
}
