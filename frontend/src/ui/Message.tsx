import type { ReactNode } from "react";

/** Ortada tek mesaj: erişimin yok, ulaşılamıyor, sayfa yok. */
export function Message({ title, children, actions }: { title: string; children?: ReactNode; actions?: ReactNode }) {
  return (
    <section className="ez-empty ez-message">
      <h1>{title}</h1>
      {children}
      {actions && <div className="ez-actions">{actions}</div>}
    </section>
  );
}
