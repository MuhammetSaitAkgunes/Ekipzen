import type { Company, CompanyListItem } from "../api/companies";
import { canReadOpenings } from "../api/documentOpenings";
import { canManageRetention } from "../api/retention";
import { paths } from "../paths";
import type { MenuItem } from "./Shell";

const panel: MenuItem = { to: paths.advisorPanel, text: "Müşavir paneli", icon: "grid" };
const companiesItem: MenuItem = { to: paths.home, text: "Firmalarım", icon: "company", end: true };
const reminders: MenuItem = { to: paths.reminders, text: "Hatırlatmalar", icon: "bell" };
const expiring: MenuItem = { to: paths.expiringDocuments, text: "Belge süreleri", icon: "hourglass" };

const only = (isShown: boolean | undefined, item: MenuItem) => (isShown ? [item] : []);

/** Tek firmaya bağlı olmayan sayfaların menüsü. Çalışanın bu sayfalarda işi yoktur. */
export const officeMenu = (companies: CompanyListItem[], isAdvisor: boolean): MenuItem[][] => [
  [...only(isAdvisor, panel), companiesItem, ...only(isAdvisor, reminders)],
  companies.some(({ role }) => role !== "Employee") ? [{ to: paths.allGaps, text: "Eksik belgeler", icon: "missing" }, expiring] : [],
];

/** @param company Okunana kadar boştur; role bağlı satırlar o zaman eklenir. */
export const companyMenu = (id: number, company: Company | undefined, hasOthers: boolean): MenuItem[][] => [
  [...only(company?.role === "Advisor", panel), ...only(hasOthers, companiesItem)],
  [{ to: paths.company(id), text: "Başlangıç", icon: "home", end: true }],
  [
    { to: paths.employees(id), text: "Personel", icon: "team" },
    { to: paths.submissions(id), text: "Gelen belgeler", icon: "inbox" },
    { to: paths.companyGaps(id), text: "Eksik belgeler", icon: "missing" },
    expiring,
    ...only(company && canReadOpenings(company.role), { to: paths.documentOpenings(id), text: "Belge erişim kaydı", icon: "eye" }),
    ...only(company && canManageRetention(company.role), { to: paths.retention(id), text: "Saklama süresi", icon: "archive" }),
  ],
  [
    { to: paths.leaves(id), text: "İzinler", icon: "sun" },
    { to: paths.workPatterns(id), text: "Çalışma düzeni", icon: "week" },
    { to: paths.timesheets(id), text: "Puantaj", icon: "grid" },
  ],
  [
    { to: paths.closing(id), text: "Ay kapanışı", icon: "moon" },
    { to: paths.payroll(id), text: "Bordro", icon: "pay" },
    { to: paths.payrollFiles(id), text: "Bordro dosyaları", icon: "files" },
    { to: paths.payRules(id), text: "Hesap kuralları", icon: "tune" },
  ],
];
