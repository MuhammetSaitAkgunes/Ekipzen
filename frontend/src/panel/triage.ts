import type { AwaitedPayroll, PanelCompany, PanelStatus } from "../api/reminders";

export type ReadCompany = PanelCompany & { status: PanelStatus };

/** Panelin sayıları ve süzgeçleri. */
export type Job = "months" | "payrolls" | "documents" | "done";

/** Belgesi eksik ya da dolmuş değil, ama süresi yaklaşan var: firmaya hatırlatılacak başka bir şey kalmamıştır. */
export const isExpiringSoon = ({ concernsCompany, months, expired, missing }: PanelStatus) => concernsCompany && months.length + expired + missing === 0;

const hasDocumentJob = (status: PanelStatus) => status.expired + status.missing > 0 || isExpiringSoon(status);

const waitsFor = {
  months: ({ status }: ReadCompany) => status.months.length > 0,
  payrolls: ({ status }: ReadCompany) => status.payrolls.length > 0,
  documents: ({ status }: ReadCompany) => hasDocumentJob(status),
};

/** Soldan sağa üç iş: ay kapanışı, bordro onayı, belgeler. */
export const jobsOf = (company: ReadCompany) => [waitsFor.months(company), waitsFor.payrolls(company), waitsFor.documents(company)] as const;

const isRead = (company: PanelCompany): company is ReadCompany => company.status !== null;

/**
 * Firmalar bekledikleri işe göre; hepsi sunucunun sırasında. Bir firma birden çok işte sayılabilir.
 * @property unread Şu an okunamayan, durumu bilinmeyenler.
 */
export const triage = (companies: PanelCompany[]) => {
  const read = companies.filter(isRead);
  const waiting = read.filter((company) => jobsOf(company).includes(true));
  return {
    unread: companies.filter((company) => !isRead(company)),
    waiting,
    months: read.filter(waitsFor.months),
    payrolls: read.filter(waitsFor.payrolls),
    documents: read.filter(waitsFor.documents),
    done: read.filter((company) => !waiting.includes(company)),
  };
};

export type Triage = ReturnType<typeof triage>;

/** Onaylanabilecek en eski bordro; hesap her ay bir öncekine dayanır. */
export const findNextPayroll = (companies: ReadCompany[]) =>
  companies
    .flatMap((company) => company.status.payrolls.filter(({ canBeCalculated }) => canBeCalculated).map((payroll: AwaitedPayroll) => ({ company, payroll })))
    .reduce<{ company: ReadCompany; payroll: AwaitedPayroll } | undefined>((oldest, next) => (oldest && oldest.payroll.month <= next.payroll.month ? oldest : next), undefined);
