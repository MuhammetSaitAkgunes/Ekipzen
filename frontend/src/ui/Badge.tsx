import type { ReactNode } from "react";

export function Badge({ tone = "neutral", children }: { tone?: "neutral" | "warning"; children: ReactNode }) {
  return <span className={`ez-badge ez-badge--${tone}`}>{children}</span>;
}
