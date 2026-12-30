import type { ButtonHTMLAttributes, ComponentProps, ReactNode } from "react";
import { Link } from "react-router";
import { Icon, type IconName } from "./Icon";

/**
 * @property variant `moon` ve `night` yalnız koyu alanda durur; `moon` oranın tek ana eylemidir.
 * @property icon Yazısı olmayan düğme yalnız simgedir ve `aria-label` ister.
 */
type Look = {
  variant?: "primary" | "moon" | "night" | "soft" | "secondary" | "quiet";
  size?: "md" | "lg";
  block?: boolean;
  icon?: IconName;
};

const classes = ({ variant = "primary", size = "md", block }: Look, isIconOnly: boolean) =>
  ["ez-btn", `ez-btn--${variant}`, size === "lg" && "ez-btn--lg", block && "ez-btn--block", isIconOnly && "ez-btn--icon"].filter(Boolean).join(" ");

export function Button({ variant, size, block, icon, type = "button", children, ...rest }: Look & ButtonHTMLAttributes<HTMLButtonElement>) {
  return (
    <button type={type} className={classes({ variant, size, block }, !children)} {...rest}>
      {icon && <Icon name={icon} />}{children}
    </button>
  );
}

export function ButtonLink({ variant, size, block, icon, children, ...rest }: Look & ComponentProps<typeof Link>) {
  return <Link className={classes({ variant, size, block }, !children)} {...rest}>{icon && <Icon name={icon} />}{children}</Link>;
}

/** Başka bir siteye giden düğme; açılan site Ekipzen'in sekmesine uzanamaz. */
export function ExternalLink({ variant, size, block, icon, children, href }: Look & { href: string; children: ReactNode }) {
  return <a className={classes({ variant, size, block }, !children)} href={href} target="_blank" rel="noopener noreferrer">{icon && <Icon name={icon} />}{children}</a>;
}
