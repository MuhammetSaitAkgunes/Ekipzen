const MAX_ID = 2_147_483_647;

/** Adresteki kayıt numarası. Sunucuda `int` olmayan adres hiçbir uca uymaz. */
export const parseId = (text = "") => (/^[1-9]\d{0,9}$/.test(text) && Number(text) <= MAX_ID ? Number(text) : null);

/** Personel kartının adresle açılan bölümleri. */
export const cardParts = ["izin", "calisma-duzeni", "ucret", "sigorta-vergi", "giris", "icra", "hesap-kurallari"] as const;
export type CardPart = (typeof cardParts)[number];

export const paths = {
  login: "/giris",
  invite: "/davet",
  forgotPassword: "/parolami-unuttum",
  resetPassword: "/parola-sifirla",
  home: "/app",
  expiringDocuments: "/app/belge-sureleri",
  twoFactorSetup: "/app/iki-adimli-giris",
  allGaps: "/app/eksik-belgeler",
  advisorPanel: "/app/musavir-paneli",
  reminders: "/app/hatirlatmalar",
  company: (id: number) => `/app/f/${id}`,
  companyGaps: (companyId: number) => `/app/f/${companyId}/eksik-belgeler`,
  leaves: (companyId: number) => `/app/f/${companyId}/izinler`,
  workPatterns: (companyId: number) => `/app/f/${companyId}/calisma-duzeni`,
  payRules: (companyId: number) => `/app/f/${companyId}/hesap-kurallari`,
  timesheets: (companyId: number, month?: string) => `/app/f/${companyId}/puantaj${month ? `?ay=${month}` : ""}`,
  employeeTimesheet: (companyId: number, id: number, month: string) => `/app/f/${companyId}/puantaj/${id}?ay=${month}`,
  closing: (companyId: number, month?: string) => `/app/f/${companyId}/ay-kapanisi${month ? `?ay=${month}` : ""}`,
  payrollFiles: (companyId: number, month?: string) => `/app/f/${companyId}/dosyalar${month ? `?ay=${month}` : ""}`,
  myLeaves: (companyId: number) => `/app/f/${companyId}/ben`,
  payroll: (companyId: number, month?: string) => `/app/f/${companyId}/bordro${month ? `?ay=${month}` : ""}`,
  payrollPerson: (companyId: number, id: number, month: string) => `/app/f/${companyId}/bordro/${id}?ay=${month}`,
  myPayslips: (companyId: number) => `/app/f/${companyId}/ben/bordrolar`,
  myDocuments: (companyId: number) => `/app/f/${companyId}/ben/belgeler`,
  /** @param employeeId Verilirse yalnız o personelin belgeleri. */
  documentOpenings: (companyId: number, employeeId?: number) => `/app/f/${companyId}/belge-erisimleri${employeeId ? `?personel=${employeeId}` : ""}`,
  retention: (companyId: number) => `/app/f/${companyId}/saklama-suresi`,
  submissions: (companyId: number) => `/app/f/${companyId}/gelen-belgeler`,
  employees: (companyId: number) => `/app/f/${companyId}/personel`,
  newEmployee: (companyId: number) => `/app/f/${companyId}/personel/yeni`,
  importEmployees: (companyId: number) => `/app/f/${companyId}/personel/aktar`,
  /** @param part Kartın sağdaki listeden açılan bölümü; verilmezse belgeler görünür. */
  employee: (companyId: number, id: number, part?: CardPart) => `/app/f/${companyId}/personel/${id}${part ? `?bolum=${part}` : ""}`,
  editEmployee: (companyId: number, id: number) => `/app/f/${companyId}/personel/${id}/duzelt`,
  rehireEmployee: (companyId: number, id: number) => `/app/f/${companyId}/personel/${id}/yeniden-ise-al`,
};
