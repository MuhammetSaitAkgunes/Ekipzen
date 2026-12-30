import { useEffect, useRef, type ReactNode } from "react";
import { Link, NavLink } from "react-router";
import { useSession } from "../auth/useSession";
import { paths } from "../paths";
import { Avatar } from "../ui/Avatar";
import { Button } from "../ui/Button";
import { Icon, type IconName } from "../ui/Icon";
import { Logo } from "../ui/Logo";
import { useLeave } from "./useLeave";

export type MenuItem = { to: string; text: string; icon: IconName; end?: boolean };

/** @property title Tarayıcı sekmesinin adı. @property companyName Açık firma; firma ekranlarında her zaman görünür. */
type Props = { title: string; companyName?: string; menu: MenuItem[][]; children: ReactNode };

/** Çerçeve: solda logo, firma, menü ve kişi. Dar ekranda menü üste geçer. */
export const Shell = ({ title, companyName, menu, children }: Props) => (
  <div className="ez-frame">
    <title>{`${title} · Ekipzen`}</title>
    <header className="ez-rail">
      <Link to={paths.home} className="ez-rail__home"><Logo /></Link>
      {companyName && <p className="ez-rail__firm"><Avatar name={companyName} look="firm" /><span>{companyName}</span></p>}
      <Menu label={companyName ? "Firma menüsü" : "Menü"} groups={menu} />
      <Person />
    </header>
    <main className="ez-main">{children}</main>
  </div>
);

const Menu = ({ label, groups }: { label: string; groups: MenuItem[][] }) => (
  <nav className="ez-menu" aria-label={label}>
    {groups.filter((items) => items.length > 0).map((items) => (
      <div key={items[0]!.to} className="ez-menu__group">
        {items.map(({ to, text, icon, end }) => (
          <NavLink key={to} to={to} end={end}>{({ isActive }) => <MenuText icon={icon} text={text} isActive={isActive} />}</NavLink>
        ))}
      </div>
    ))}
  </nav>
);

/** Dar ekranda menü yana, alçak ekranda aşağı kayar; açık sayfanın adı görünen yerde kalmalı. */
const reveal = (link: HTMLElement, menu: HTMLElement) => {
  const { offsetTop: top, offsetHeight: height } = link;
  menu.scrollLeft = link.offsetLeft - (menu.clientWidth - link.offsetWidth) / 2;
  menu.scrollTop = Math.min(top, Math.max(menu.scrollTop, top + height - menu.clientHeight));
};

function MenuText({ icon, text, isActive }: { icon: IconName; text: string; isActive: boolean }) {
  const name = useRef<HTMLSpanElement>(null);
  useEffect(() => {
    const link = name.current?.closest("a");
    const menu = link?.closest("nav");
    if (!isActive || !link || !menu) return;
    // Yazı tipi ve firmanın adı sonradan gelir, menünün ölçüsü değişir. İzleyici ilk ölçüde de çağırır.
    const sizes = new ResizeObserver(() => reveal(link, menu));
    const watch = () => [menu, ...menu.children].forEach((part) => sizes.observe(part));
    // Role bağlı bölüm de sonradan eklenir; öbür bölümlerin ölçüsünü değiştirmediği için ayrıca izlenir.
    const groups = new MutationObserver(watch);
    groups.observe(menu, { childList: true });
    watch();
    return () => {
      groups.disconnect();
      sizes.disconnect();
    };
  }, [isActive]);
  return <><Icon name={icon} /><span ref={name}>{text}</span></>;
}

function Person() {
  const user = useSession()?.user;
  const leave = useLeave();
  return (
    <div className="ez-rail__user">
      {user && <Avatar name={user.name} look="small" />}
      <span title={user?.email}>{user?.name}</span>
      <Button variant="quiet" icon="logout" aria-label="Çıkış yap" title="Çıkış yap" onClick={() => void leave()} />
    </div>
  );
}
