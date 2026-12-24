import type { ButtonHTMLAttributes, ComponentProps } from "react";
import { Link } from "react-router";

type Look = { variant?: "primary" | "secondary"; size?: "md" | "lg"; block?: boolean };

const classes = ({ variant = "primary", size = "md", block }: Look) =>
  ["ez-btn", `ez-btn--${variant}`, `ez-btn--${size}`, block && "ez-btn--block"].filter(Boolean).join(" ");

export function Button({ variant, size, block, type = "button", ...rest }: Look & ButtonHTMLAttributes<HTMLButtonElement>) {
  return <button type={type} className={classes({ variant, size, block })} {...rest} />;
}

export function ButtonLink({ variant, size, block, ...rest }: Look & ComponentProps<typeof Link>) {
  return <Link className={classes({ variant, size, block })} {...rest} />;
}
