import type { ReactNode } from "react";
import { Link } from "react-router";
import type { Folder } from "../api/documents";
import { useEmployeeLogin, type EmployeeLogin } from "../api/employeeLogin";
import { useGarnishments, type Garnishment } from "../api/garnishments";
import { useEmployeeLeaves, useWorkPatterns, type LeaveAccount, type WorkPattern } from "../api/leaves";
import { usePayrollStatuses, usePayRules, useWages, type PayTerm } from "../api/pay";
import { formatSince } from "../hesap/starts";
import { currentPattern, formatDays, summarizeWeek, weekdays } from "../izin/fields";
import { paths, type CardPart } from "../paths";
import { addYears, formatDate } from "../ui/dates";
import { Icon, type IconName } from "../ui/Icon";
import { Ring } from "../ui/Ring";
import { Section } from "../ui/Section";

type Props = {
  folder: Folder;
  open: CardPart | undefined;
};

/** Kartın öteki bölümleri: her satır durumunu söyler, basınca bölüm solda açılır. */
export const CardLinks = ({ folder, open }: Props) => (
  <Section title="Bölümler" flush>
    <ul className="ez-links">
      {open && <Row folder={folder} icon="document" label="Belgeler" value="Belgelere dön" />}
      <LeaveRow folder={folder} open={open} />
      <PatternRow folder={folder} open={open} />
      <Row folder={folder} open={open} part="ucret" icon="cash" label="Ücret" value={read(useWages(folder), ({ wages }) => sinceOf(wages))} />
      <Row folder={folder} open={open} part="sigorta-vergi" icon="shield" label="Sigorta ve vergi" value={read(usePayrollStatuses(folder), ({ statuses }) => sinceOf(statuses))} />
      <Row folder={folder} open={open} part="giris" icon="key" label="Çalışanın girişi" value={read(useEmployeeLogin(folder), ({ state }) => loginStates[state])} />
      <Row folder={folder} open={open} part="icra" icon="gavel" label="İcra" value={read(useGarnishments(folder), describeGarnishments)} />
      <Row folder={folder} open={open} part="hesap-kurallari" icon="tune" label="Hesap kuralları" value={read(usePayRules(folder), ({ applied }) => (applied.some(({ source }) => source === "Employee") ? "Kişiye özel" : "Firmayla aynı"))} />
    </ul>
  </Section>
);

type Query<T> = { data: T | undefined; isError: boolean };

/** Satırın okunurken ve okunamayınca da bir sözü olur; nedenini açılan bölüm yazar. */
const read = <T, R extends ReactNode>({ data, isError }: Query<T>, describe: (data: T) => R): R | string => {
  if (data !== undefined) return describe(data);
  return isError ? "Okunamadı" : "Yükleniyor…";
};

const loginStates: Record<EmployeeLogin["state"], string> = { None: "Kapalı", Open: "Açık", Ended: "Kapandı" };

const sinceOf = (terms: PayTerm[]) => {
  const current = terms.find(({ isCurrent }) => isCurrent);
  return current ? formatSince(current.effectiveFrom) : "Girilmedi";
};

const describeGarnishments = (files: Garnishment[]) => {
  const count = (status: string) => files.filter(({ garnishment }) => garnishment.status === status).length;
  if (count("Open") > 0) return `${count("Open")} açık dosya`;
  if (count("Suspended") > 0) return `${count("Suspended")} durdurulan dosya`;
  return files.length > 0 ? "Hepsi kapandı" : "Yok";
};

type RowProps = Partial<Props> & { folder: Folder; part?: CardPart; icon?: IconName; before?: ReactNode; label: string; value: ReactNode; children?: ReactNode };

const Row = ({ folder: { companyId, employeeId }, open, part, icon = "document", before, label, value, children }: RowProps) => (
  <li>
    <Link to={paths.employee(companyId, employeeId, part)} aria-current={part && part === open ? "true" : undefined}>
      {before ?? <span className="ez-ico"><Icon name={icon} /></span>}
      <span>{label} <strong>{value}</strong>{children}</span>
      <Icon name="right" size={18} />
    </Link>
  </li>
);

function LeaveRow({ folder, open }: Props) {
  const leaves = useEmployeeLeaves(folder);
  const account = leaves.data?.accounts[0];
  const isFirstPeriod = leaves.data?.accounts.length === 1;
  const shared = { folder, open, part: "izin", icon: "sun", label: "Kalan yıllık izin" } as const;
  if (!account) return <Row {...shared} value={read(leaves, () => "Girilmedi")} />;
  const earned = account.available + usedDays(account);
  return (
    <Row {...shared} before={earned > 0 ? <Ring share={Math.max(0, account.available / earned)} size={40} width={6} /> : undefined} value={<span className="ez-big">{formatDays(account.available)}</span>}>
      {earned > 0 ? <span> Kazanılan {formatDays(earned)}den</span> : isFirstPeriod && <FirstRight account={account} />}
    </Row>
  );
}

const usedDays = ({ entries }: LeaveAccount) =>
  -entries.filter(({ kind }) => kind === "Usage" || kind === "UsageReversal").reduce((sum, { days }) => sum + days, 0);

/** Yıllık izin ilk hizmet yılı dolunca doğar. Yeniden işe alınanın eski hizmeti de sayıldığı için ona tarih söylenmez. */
const FirstRight = ({ account: { start, end } }: { account: LeaveAccount }) => (end ? null : <span> İlk hak: {formatDate(addYears(start, 1))}</span>);

function PatternRow({ folder, open }: Props) {
  const own = useWorkPatterns(folder);
  const company = useWorkPatterns({ companyId: folder.companyId });
  const mine = currentPattern(own.data);
  const pattern = mine ?? currentPattern(company.data);
  const shared = { folder, open, part: "calisma-duzeni", icon: "week" } as const;
  const isRead = own.data && (mine || company.data);
  if (!isRead || !pattern) return <Row {...shared} label="Çalışma düzeni" value={read({ data: isRead, isError: own.isError || company.isError }, () => "Girilmedi")} />;
  return <Row {...shared} label={mine ? "Kendi çalışma düzeni" : "Firmanın çalışma düzeni"} value={<Week pattern={pattern} />} />;
}

/** Haftanın günleri baş harfiyle, çalışılanlar dolu. */
const Week = ({ pattern: { days } }: { pattern: WorkPattern }) => (
  <>
    <span className="ez-sr">{summarizeWeek(days).join(", ")}</span>
    <span className="ez-week" aria-hidden="true">
      {days.map(({ day, kind }) => <i key={day} className={kind === "Work" ? undefined : "is-off"}>{weekdays[day].charAt(0)}</i>)}
    </span>
  </>
);
