import { Icon, type IconName } from "./Icon";

/** @property isInForce Bugün geçerli olan adım öne çıkar. @property quote Kişinin yazdığı gerekçe. */
export type LogEntry = { key: string; icon: IconName; title: string; detail: string; quote?: string; isInForce?: boolean };

/** Kim ne zaman ne yaptı, yeniden eskiye. */
export const Log = ({ entries }: { entries: LogEntry[] }) => (
  <ol className="ez-log">
    {entries.map(({ key, icon, title, detail, quote, isInForce }) => (
      <li key={key}>
        <span className={isInForce ? "ez-log__dot ez-log__dot--on" : "ez-log__dot"}><Icon name={icon} size={18} /></span>
        <div>
          <strong>{title}</strong>
          <p className="ez-meta">{detail}</p>
          {quote && <p className="ez-quote">Gerekçe: {quote}</p>}
        </div>
      </li>
    ))}
  </ol>
);
