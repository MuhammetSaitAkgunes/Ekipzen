import type { ReactNode } from "react";
import { Icon, type IconName } from "./Icon";

type Props = {
  icon?: IconName;
  /** Simgenin yerine: kişinin dairesi. */
  before?: ReactNode;
  title: ReactNode;
  badges?: ReactNode;
  /** Başlığın altındaki satırlar. */
  details?: ReactNode;
  actions?: ReactNode;
  /** Düğmelerin hangi satıra ait olduğunu ekran okuyucuya söyler. */
  label?: string;
  /** Satırın altında açılan form, soru ya da hata. */
  children?: ReactNode;
};

/** Listedeki bir kayıt: ne olduğu, durumu ve onunla yapılabilecekler. */
export const Item = ({ icon = "document", before, title, badges, details, actions, label, children }: Props) => (
  <li className="ez-item">
    {before ?? <span className="ez-ico"><Icon name={icon} /></span>}
    <div className="ez-item__main">
      <div className="ez-item__title"><h3>{title}</h3>{badges}</div>
      {details}
    </div>
    {actions && <div className="ez-item__acts" role={label ? "group" : undefined} aria-label={label}>{actions}</div>}
    {children}
  </li>
);
