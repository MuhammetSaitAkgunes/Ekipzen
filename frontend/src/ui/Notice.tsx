import type { ReactNode } from "react";
import { Icon } from "./Icon";
import { toneIcons, type Tone } from "./Badge";

type Props = { tone?: Exclude<Tone, "neutral">; role?: "status" | "alert"; children: ReactNode; actions?: ReactNode };

/** Sayfanın içindeki kısa bildirim. @param role Ekrana sonradan gelen bildirim ekran okuyucuya söylenmelidir. */
export const Notice = ({ tone = "success", role, children, actions }: Props) => (
  <div className={`ez-notice ez-notice--${tone}`}>
    <Icon name={toneIcons[tone]} size={22} />
    <div className="ez-notice__text" role={role}>{children}</div>
    {actions}
  </div>
);
