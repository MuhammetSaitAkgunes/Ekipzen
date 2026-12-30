import type { ReactNode } from "react";
import { Link } from "react-router";
import { Help } from "./Disclosure";
import { Icon, type IconName } from "./Icon";

type Props = {
  title: string;
  /** Başlığın üstündeki küçük satır. */
  kicker?: string;
  /** Bir üst sayfaya dönüş. */
  back?: { to: string; text: string };
  /** Sayfanın şu anki halini söyleyen tek cümle. */
  lead?: ReactNode;
  chips?: ReactNode;
  help?: ReactNode;
  actions?: ReactNode;
  /** Başlığın önünde: kişinin dairesi. */
  before?: ReactNode;
  /** Yazının sağında: halka, sayılar ya da çizim. */
  aside?: ReactNode;
  /** Alanın altındaki şerit: yılın ayları. */
  foot?: ReactNode;
};

/** Bu uzunluktan sonra başlık küçülür, dar ekranda dört beş satıra yayılmaz. */
const LONG_TITLE = 32;

/** Her ekranın koyu açılış alanı: neredeyim, durum ne, neye basılacak. */
export const Hero = ({ title, kicker, back, lead, chips, help, actions, before, aside, foot }: Props) => (
  <div className="ez-hero">
    <div className={help ? "ez-hero__body ez-hero__body--help" : "ez-hero__body"}>
      {before}
      <div className="ez-hero__text">
        {back && <Link className="ez-back" to={back.to}><Icon name="left" size={18} />{back.text}</Link>}
        <h1 className={title.length > LONG_TITLE ? "ez-hero__long" : undefined}>{kicker && <><small>{kicker}</small> </>}{title}</h1>
        {lead && <div className="ez-hero__lead">{lead}</div>}
        {chips && <div className="ez-chips">{chips}</div>}
      </div>
      {aside}
      {actions && <div className="ez-hero__act">{actions}</div>}
    </div>
    {help && <div className="ez-hero__help"><Help about={title}>{help}</Help></div>}
    {foot}
  </div>
);

export const Chip = ({ icon, children }: { icon: IconName; children: ReactNode }) => <span className="ez-chip"><Icon name={icon} size={18} />{children}</span>;
