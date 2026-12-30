import type { ReactNode } from "react";
import { Icon, type IconName } from "./Icon";

export type Tone = "neutral" | "success" | "warning" | "danger";

/** Durum yalnız renkle anlatılmaz; her tonun kendi işareti vardır. */
export const toneIcons: Record<Tone, IconName> = { neutral: "dash", success: "check", warning: "warning", danger: "alert" };

export const Badge = ({ tone = "neutral", icon = toneIcons[tone], children }: { tone?: Tone; icon?: IconName; children: ReactNode }) => (
  <span className={`ez-badge ez-badge--${tone}`}><Icon name={icon} size={15} />{children}</span>
);
