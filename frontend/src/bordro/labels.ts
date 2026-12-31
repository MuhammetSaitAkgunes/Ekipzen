import type {
  ComparisonState, EarningKind, EmployerDiscount, MealPayment, PayrollState, PayrollWarning, PayslipGarnishment, PayslipNotice, StatementLine,
  TaxBaseSource,
} from "../api/payroll";

import type { IconName } from "../ui/Icon";

type Tone = "neutral" | "success" | "warning" | "danger";

export const states: Record<PayrollState, { name: string; tone: Tone }> = {
  MonthOpen: { name: "Ay kapanmadı", tone: "neutral" },
  Draft: { name: "Onay bekliyor", tone: "warning" },
  Approved: { name: "Müşavir onayladı", tone: "success" },
};

export const stateIcons: Record<PayrollState, IconName> = { MonthOpen: "clock", Draft: "hourglass", Approved: "check" };

export const comparisons: Record<ComparisonState, { name: string; tone: Tone }> = {
  NotEntered: { name: "Karşılaştırılmadı", tone: "neutral" },
  Matches: { name: "Tutuyor", tone: "success" },
  Differs: { name: "Fark var", tone: "danger" },
  NotCalculated: { name: "Hesaplanamadı", tone: "warning" },
};

/** Karşılaştırılan kalemler, bordrodaki sırayla. Şablondaki sütun adları da bunlardır. */
export const lines: Record<StatementLine, string> = {
  GrossPay: "Brüt kazanç",
  PremiumBase: "SGK matrahı",
  EmployeePremium: "SGK işçi payı",
  EmployeeUnemployment: "İşsizlik işçi payı",
  TaxBase: "Gelir vergisi matrahı",
  CumulativeTaxBase: "Yıl içi vergi matrahı",
  IncomeTaxExemption: "Asgari ücret gelir vergisi istisnası",
  IncomeTax: "Kesilen gelir vergisi",
  StampTaxExemption: "Asgari ücret damga vergisi istisnası",
  StampTax: "Kesilen damga vergisi",
  NetPay: "Net ücret",
  Garnishments: "İcra ve nafaka kesintisi",
  OtherDeductions: "Avans ve öteki kesintiler",
  AmountPayable: "Net ödenen",
  EmployerPremium: "SGK işveren payı",
  EmployerUnemployment: "İşsizlik işveren payı",
  EmployerPremiumAndUnemployment: "SGK ve işsizlik işveren payı",
};

export const lineNames = Object.keys(lines) as StatementLine[];

export const earnings: Record<EarningKind, string> = {
  Wage: "Aylık ücret",
  Overtime: "Fazla çalışma",
  ExtraHours: "Fazla süreli çalışma",
  RestDayWork: "Hafta tatilinde çalışma",
  HolidayWork: "Resmî tatilde çalışma",
  Bonus: "İkramiye ve prim",
  Transport: "Yol parası",
  Other: "Öteki ödemeler",
  Meal: "Yemek yardımı",
};

export const notices: Record<PayslipNotice, string> = {
  EarlierEmployerNotEntered: "Vergi matrahı sıfırdan başlatıldı. Kişi yıl içinde başka bir işyerinde çalıştıysa oradaki matrahı yazın.",
  EnteredTaxBasesNotUsed: "Vergi matrahı önceki ayın onaylı bordrosundan alındı, girdilerde yazılı olan kullanılmadı.",
  GarnishmentClosedSince: "Bu ay açık olan bir icra dosyası sonradan kapatılmış. Kapanan dosya hesaba girmedi.",
  PremiumCarryUnknown: "Önceki iki aydan birine ek ödeme yazılmış, ama o ayın onaylı bir hesabı yok. Ödeme prim tavanını aştıysa aşan kısım bu ayın primine de girer; bu hesapta yok.",
  BasesOutdated: "Vergi matrahı ya da icraya önce kesilen toplam, önceki ayların bugünkü haline uymuyor: önceki bir ay sonradan değişmiş ya da onayı düşmüş. Kesilen vergi ya da icra yanlış olabilir.",
};

/** İstisna satırları sıfır olunca yazılmaz; nedeni söylenmezse sonuç hesap hatası sanılır. */
export const exemptionNotApplied = "Asgari ücret istisnası uygulanmadı, vergi bu yüzden daha yüksek: kişinin sigorta ve vergi durumunda \"Uygulanmıyor\" seçili. Kişi yalnız burada çalışıyorsa ay geri açılıp durum düzeltilmeli.";

export const warnings: Record<PayrollWarning, string> = {
  MealDaysExceedWorkedDays: "Yemek günü çalışılan günden çok. Yemek istisnası fazla uygulanmış olabilir.",
  WorkedDaysMissing: "Çalışılan gün bilinmediği için yemek günüyle karşılaştırılamadı.",
};

export const taxBaseSources: Record<TaxBaseSource, string> = {
  YearStart: "Yılın ilk ayı, matrah sıfırdan başladı.",
  StartedHere: "Kişi bu ay işe girdi, matrah sıfırdan başladı.",
  EarlierPayroll: "Önceki matrah, önceki ayın onaylı bordrosundan alındı.",
  Entered: "Önceki matrah elle yazıldı.",
  ExternalStatement: "Önceki vergi matrahı müşavirin dosyasından, istisna matrahı Ekipzen'in hesabından.",
};

export const garnishmentStates: Record<PayslipGarnishment["state"], string> = {
  Deducted: "Kesildi",
  Waiting: "Sırada bekliyor, kesilmedi",
  Suspended: "Durdurulmuş, kesilmedi",
  PaidOff: "Borcu bitmiş, kesilmedi",
};

export const mealPayments: Record<MealPayment, string> = { Cash: "Nakit, ücretle birlikte", Card: "Yemek kartı ya da çeki" };

export const employerDiscounts: Record<EmployerDiscount, string> = {
  None: "İndirim yok",
  General: "Genel indirim",
  Manufacturing: "İmalat sektörü indirimi",
};
