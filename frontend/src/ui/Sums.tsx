import type { ReactNode } from "react";

/** Adı solda, sayısı sağda kısa toplamlar. */
export const Sums = ({ rows }: { rows: [name: string, value: ReactNode][] }) => (
  <dl className="ez-sums">{rows.map(([name, value]) => <div key={name}><dt>{name}</dt><dd>{value}</dd></div>)}</dl>
);
