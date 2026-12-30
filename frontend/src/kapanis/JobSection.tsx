import type { ReactNode } from "react";
import type { ClosingItem } from "../api/closings";
import type { Month } from "../api/timesheets";
import { Avatar } from "../ui/Avatar";
import { ButtonLink } from "../ui/Button";
import { formatShortDate } from "../ui/dates";
import { Icon } from "../ui/Icon";
import { Section } from "../ui/Section";
import { describeJob, jobOf, nameOf } from "./labels";
import { groupJobs, type JobGroup } from "./summary";

type Props = { companyId: number; month: Month; title: string; tone: "danger" | "warning"; help: ReactNode; items: ClosingItem[] };

/** Düzeltilecek işler, kişi kişi; her satır düzeltildiği ekrana götürür. */
export function JobSection({ companyId, month, title, tone, help, items }: Props) {
  if (items.length === 0) return null;
  const linkOf = ({ person, screen, items: jobs }: JobGroup) => screen?.to(companyId, person?.id ?? 0, month, partOf(jobs));
  return (
    <Section title={title} count={items.length} tone={tone} help={help} flush>
      <ul>
        {groupJobs(items).map((group, index) => <Row key={`${group.person?.id}-${group.screen?.text}`} group={group} tone={tone} to={linkOf(group)} isFirst={index === 0} />)}
      </ul>
    </Section>
  );
}

/** İşlerin hepsi kartın aynı bölümündeyse o bölüm açılır. */
const partOf = (items: ClosingItem[]) => {
  const [first, ...others] = new Set(items.map((item) => jobOf(item).part));
  return others.length === 0 ? first : undefined;
};

type RowProps = { group: JobGroup; tone: Props["tone"]; to: string | undefined; isFirst: boolean };

function Row({ group: { person, screen, items }, tone, to, isFirst }: RowProps) {
  const name = person ? nameOf(person) : "Bütün firma";
  const look = isFirst ? "primary" : "soft";
  return (
    <li className="ez-task">
      {person ? <Avatar name={name} /> : <span className="ez-ico"><Icon name={jobOf(items[0]!).icon} /></span>}
      <div>
        <strong>{name}</strong>
        <p className={`ez-what ez-what--${tone}`}>{items.map((item) => <Job key={`${item.issue}-${item.notice}-${item.gap}-${item.date}`} item={item} />)}</p>
      </div>
      {to && screen && <ButtonLink variant={tone === "danger" ? look : "quiet"} to={to} aria-label={`${screen.text}: ${name}`}>{screen.text}</ButtonLink>}
    </li>
  );
}

/** Puantaj işinin tarihi o gündür; ötekilerde tarih, kişinin ayda iki dönemi olduğunu ve hangisinin kastedildiğini söyler. */
const Job = ({ item }: { item: ClosingItem }) => {
  const date = item.date && formatShortDate(item.date);
  return (
    <>
      <span><Icon name={jobOf(item).icon} size={18} /><span>{date && !item.issue && `${date} girişli dönem: `}{describeJob(item)}</span></span>
      {date && item.issue && <span><Icon name="calendar" size={18} />{date}</span>}
    </>
  );
};
