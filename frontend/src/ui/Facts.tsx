import type { ReactNode } from "react";
import { Icon, type IconName } from "./Icon";

export type Fact = { icon: IconName; name: string; value: ReactNode };

/** Adı ve değeriyle kısa bilgiler. */
export const Facts = ({ facts }: { facts: Fact[] }) => (
  <dl className="ez-facts">
    {facts.map(({ icon, name, value }) => <div key={name}><Icon name={icon} size={22} /><dt>{name}</dt><dd>{value}</dd></div>)}
  </dl>
);
