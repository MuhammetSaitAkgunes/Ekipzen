import type { ReactNode } from "react";
import { Hills } from "../ui/Drawings";
import { Logo } from "../ui/Logo";

export const AuthLayout = ({ title, subtitle, children }: { title: string; subtitle?: ReactNode; children: ReactNode }) => (
  <div className="ez-auth">
    <title>{`${title} · Ekipzen`}</title>
    <aside className="ez-auth__aside" aria-label="Ekipzen hakkında">
      <Logo />
      <p className="ez-auth__quote">Personel bilgisi ve evrakı tek yerde.</p>
      <div className="ez-auth__scene"><Hills /></div>
    </aside>
    <main className="ez-auth__main">
      <div className="ez-auth__panel">
        <h1>{title}</h1>
        {subtitle && <p className="ez-auth__subtitle">{subtitle}</p>}
        {children}
      </div>
    </main>
  </div>
);
