import type { ComponentProps, ReactNode } from "react";
import { ApiError } from "../api/client";
import { Loaded } from "../ui/Loaded";

type Query<T> = ComponentProps<typeof Loaded<T>>["query"];

/** Ayın verisi. Resmî tatilleri takvimde olmayan ay sunucuda reddedilir; yeniden denemek değil nedeni göstermek gerekir. */
export function MonthLoaded<T>({ query, children }: { query: Query<T>; children: (data: T) => ReactNode }) {
  if (query.error instanceof ApiError && query.error.status === 400) {
    return (
      <section className="ez-empty" role="status">
        <h2>Bu ayın puantajı açılamaz</h2>
        <p>{Object.values(query.error.fields).flat().join(" ")}</p>
      </section>
    );
  }
  return <Loaded query={query}>{children}</Loaded>;
}
