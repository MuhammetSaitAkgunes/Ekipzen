import type { ReactNode } from "react";
import { Link } from "react-router";
import type { PanelStatus, ReminderChannel } from "../api/reminders";
import { paths } from "../paths";
import { Avatar } from "../ui/Avatar";
import { Button } from "../ui/Button";
import { Icon } from "../ui/Icon";
import { FirmRing } from "./FirmRing";
import { describeMonth, describePayroll, describeReminder, describeReminderShortly, monthOf, shortMonth } from "./labels";
import { isExpiringSoon, jobsOf, type ReadCompany } from "./triage";

type Props = { company: ReadCompany; onRemind: (channel: ReminderChannel) => void };

/** Firmanın beklediği işler, her biri yapıldığı ekrana gider. */
export function FirmRow({ company, onRemind }: Props) {
  const { id, name, status } = company;
  return (
    <li className="ez-firm">
      <FirmRing waiting={jobsOf(company)}><Avatar name={name} /></FirmRing>
      <div className="ez-firm__title"><Link className="ez-firm__name" to={paths.company(id)}>{name}</Link></div>
      <Cell label="Ay kapanışı">
        {cut(status.months, (awaited) => (
          <Link key={awaited.month} to={paths.closing(id, monthOf(awaited))} aria-label={`${name}: ${describeMonth(awaited)}`}>
            <Icon name={awaited.isReopened ? "undo" : "moon"} size={18} /><Named name={shortMonth(awaited)} state={awaited.isReopened && "geri açıldı"} />
          </Link>
        ))}
      </Cell>
      <Cell label="Bordro onayı">
        {cut(status.payrolls, (awaited) => (
          <Link key={awaited.month} className={awaited.canBeCalculated ? "is-mine" : undefined} to={paths.payroll(id, monthOf(awaited))} aria-label={`${name}: ${describePayroll(awaited)}`}>
            <Icon name={awaited.canBeCalculated ? "pay" : "clock"} size={18} /><Named name={shortMonth(awaited)} state={!awaited.canBeCalculated && "kesin değil"} />
          </Link>
        ))}
      </Cell>
      <Cell label="Belgeler">{documentsOf(company)}</Cell>
      <div className="ez-firm__acts">
        {status.concernsCompany && (
          <div className="ez-actions" role="group" aria-label={`${name}: hatırlat`}>
            <Button variant="soft" icon="chat" aria-label={`WhatsApp'tan hatırlat: ${name}`} onClick={() => onRemind("WhatsApp")}>WhatsApp</Button>
            <Button variant="soft" icon="mail" aria-label={`E-postayla hatırlat: ${name}`} onClick={() => onRemind("Email")}>E-posta</Button>
          </div>
        )}
        {status.lastReminder && <LastReminder reminder={status.lastReminder} />}
      </div>
    </li>
  );
}

const Named = ({ name, state }: { name: string; state: string | false }) => <span>{name}{state && <small>{state}</small>}</span>;

const MOST_MONTHS = 3;

/** Eski aylar biriktiyse satır uzamasın: en eskileri düğme, kalanı sayı olur. */
const cut = <T,>(awaited: T[], draw: (item: T) => ReactNode): ReactNode[] => {
  const rest = awaited.length - MOST_MONTHS;
  return [...awaited.slice(0, MOST_MONTHS).map(draw), ...(rest > 0 ? [<span key="rest" className="ez-meta">ve {rest} ay daha</span>] : [])];
};

const documentsOf = ({ id, name, status }: ReadCompany): ReactNode[] => [
  ...(status.expired > 0 ? [<span key="expired" className="ez-cell__late"><Icon name="alert" size={18} />{status.expired} dolmuş</span>] : []),
  ...(status.missing > 0 ? [<Link key="missing" to={paths.companyGaps(id)} aria-label={`${name}: ${status.missing} eksik belgeyi aç`}><Icon name="missing" size={18} />{status.missing} eksik</Link>] : []),
  ...(isExpiringSoon(status) ? [<span key="soon" className="ez-cell__soon"><Icon name="clock" size={18} />yaklaşıyor</span>] : []),
];

const Cell = ({ label, children }: { label: string; children: ReactNode[] }) => (
  <div className="ez-cell">
    <p className="ez-cell__label">{label}</p>
    {children.length > 0 ? children : <span className="ez-cell__ok"><Icon name="check" /><span className="ez-sr">Tamam</span></span>}
  </div>
);

const LastReminder = ({ reminder }: { reminder: NonNullable<PanelStatus["lastReminder"]> }) => (
  <p className="ez-last" title={describeReminder(reminder)}><Icon name={reminder.hasWhatsApp ? "chat" : "mail"} size={16} /><span>{describeReminderShortly(reminder)}</span></p>
);
