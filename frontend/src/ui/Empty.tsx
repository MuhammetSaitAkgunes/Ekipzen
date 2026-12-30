import type { ReactNode } from "react";

/** Listenin yerini tutan boş hal. @param drawing Başlığın üstündeki çizim. */
export const Empty = ({ title, drawing, actions, children }: { title: string; drawing?: ReactNode; actions?: ReactNode; children?: ReactNode }) => (
  <section className="ez-empty">
    {drawing}
    <h2>{title}</h2>
    {children}
    {actions && <div className="ez-actions">{actions}</div>}
  </section>
);
