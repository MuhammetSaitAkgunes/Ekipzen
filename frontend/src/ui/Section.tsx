import type { ReactNode } from "react";
import type { Tone } from "./Badge";
import { Help } from "./Disclosure";

type Props = {
  title: string;
  /** Başlığın yanındaki sayı. */
  count?: number;
  tone?: Tone;
  help?: ReactNode;
  /** Başlığın sağındaki düğmeler. */
  actions?: ReactNode;
  /** Kenardan kenara liste ya da tablo; iç boşluğunu kendi verir. */
  flush?: boolean;
  children: ReactNode;
};

/** Sayfanın başlıklı bir bölümü. */
export const Section = ({ title, count, tone = "neutral", help, actions, flush, children }: Props) => (
  <section className="ez-section" aria-label={title}>
    <div className="ez-section__head">
      <h2>{title}</h2>
      {count !== undefined && <span className={`ez-count ez-count--${tone}`}>{count}</span>}
      {(help || actions) && <div className="ez-section__acts">{actions}{help && <Help about={title}>{help}</Help>}</div>}
    </div>
    {flush ? children : <div className="ez-section__body">{children}</div>}
  </section>
);
