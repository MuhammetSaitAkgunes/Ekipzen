import type { ReactNode } from "react";
import { Logo } from "../ui/Logo";

export function AuthLayout({ title, subtitle, children }: { title: string; subtitle?: ReactNode; children: ReactNode }) {
  return (
    <div className="ez-auth ez-night">
      <title>{`${title} · Ekipzen`}</title>
      <main className="ez-auth__main">
        <Logo />
        <div className="ez-auth__panel">
          <h1>{title}</h1>
          {subtitle && <p className="ez-auth__subtitle">{subtitle}</p>}
          {children}
        </div>
      </main>
      <aside className="ez-auth__aside" aria-label="Ekipzen hakkında">
        <p className="ez-auth__quote">Personel bilgisi ve evrakı tek bir arşivde.</p>
        <ul className="ez-auth__points">
          <li>Her firmanın verisi ayrı veritabanında</li>
          <li>Firma verisine yalnız iki adımlı girişle ulaşılır</li>
          <li>Müşavir yalnız yetkili olduğu firmaları görür</li>
        </ul>
      </aside>
    </div>
  );
}
