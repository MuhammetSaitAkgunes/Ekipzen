import { Icon, type IconName } from "./Icon";

/** Penceredeki adımın neye yol açacağı, madde madde. */
export const DialogList = ({ items }: { items: { icon: IconName; text: string; isWarning?: boolean }[] }) => (
  <ul className="ez-dialog__list">
    {items.map(({ icon, text, isWarning }) => <li key={text} className={isWarning ? "is-warning" : undefined}><Icon name={icon} /><span>{text}</span></li>)}
  </ul>
);
