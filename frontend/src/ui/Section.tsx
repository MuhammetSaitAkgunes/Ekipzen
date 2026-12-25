import type { ReactNode } from "react";

/** Sayfanın başlıklı bir bölümü. @param actions Başlığın yanındaki düğmeler. */
export function Section({ title, actions, children }: { title: string; actions?: ReactNode; children: ReactNode }) {
  return (
    <section className="ez-section" aria-label={title}>
      <div className="ez-head">
        <h2>{title}</h2>
        {actions && <div className="ez-head__actions">{actions}</div>}
      </div>
      {children}
    </section>
  );
}
