import type { AppliedRate, DisabilityDegree, InsuranceStatus, PayItem, PayItemInfo, PayLine, PayNotice, PayRateSource, PayrollStatusValues, WageBasis } from "../api/pay";
import type { CardPart } from "../paths";
import { formatMoney } from "../ui/money";

const number = new Intl.NumberFormat("tr-TR", { maximumFractionDigits: 2 });
export const formatNumber = (value: number) => number.format(value);

const perHour = { rate: (value: number) => `Saat ücreti × ${formatNumber(value)}`, unit: "saat" };
const perDay = { rate: (value: number) => `Günlük ücret × ${formatNumber(value)}`, unit: "gün" };

/** Hesap kalemleri, ekrandaki sırayla. @property unit Puantajdaki miktarın birimi. @property hint Kutunun açıklaması. */
export const payItems: Record<PayItem, { name: string; hint: string; rate: (value: number) => string; unit: string }> = {
  Overtime: { ...perHour, name: "Fazla çalışma", hint: "Haftada 45 saati aşan çalışmanın saati, saat ücretinin kaç katı." },
  ExtraHours: { ...perHour, name: "Fazla süreli çalışma", hint: "Haftası 45 saatten kısa olanın 45 saate kadarki fazlası, saat ücretinin kaç katı." },
  RestDayWork: { ...perDay, name: "Hafta tatilinde çalışma", hint: "Aylık ücrete ek ödenen günlük ücret. 1,5 yazılınca kişi o gün için toplam 2,5 yevmiye alır." },
  HolidayWork: { ...perDay, name: "Resmî tatilde çalışma", hint: "Aylık ücrete ek ödenen günlük ücret. Firmanız bayramda çift yevmiye veriyorsa 1 yazılır." },
  MonthlyHours: { name: "Aylık çalışma saati", unit: "saat", rate: (value) => `${formatNumber(value)} saat`, hint: "Saat ücreti, aylık ücret bu sayıya bölünerek bulunur. Küçük sayı saat ücretini yükseltir." },
  DailyMeal: { name: "Günlük yemek tutarı (KDV hariç)", unit: "gün", rate: formatMoney, hint: "Yemek günü başına, TL. Yemek kartında faturanın KDV'siz tutarı. Yazılmazsa yemek hesaba girmez." },
};

export const itemNames = Object.keys(payItems) as PayItem[];

export const sources: Record<PayRateSource, string> = { Law: "Yasal değer", Company: "Firma kuralı", Employee: "Kişi kuralı" };

export const bases: Record<WageBasis, string> = { Net: "Net", Gross: "Brüt" };

export const formatRate = ({ item, value }: Pick<AppliedRate, "item" | "value">) => payItems[item].rate(value);

export const formatQuantity = ({ rate, quantity }: PayLine) => (quantity === null ? "?" : `${formatNumber(quantity)} ${payItems[rate.item].unit}`);

const limits = { AtLeast: "En az", AtMost: "En çok" };

/** `En az 1,5.` Yasal sınırı yoksa boş. Sınırı kanun maddesi değil yargı kararı koymuş olabilir, dayanağı yanında yazar. */
export const describeLaw = ({ limit, law }: PayItemInfo) => (limit === "None" || law === null ? "" : `${limits[limit]} ${formatNumber(law)}.`);

/** @property solvedIn Kişinin kartında düzeldiği bölüm. */
export const notices: Record<PayNotice, { text: string; solvedIn?: CardPart }> = {
  WageMissing: { text: "Bu ay için geçerli bir ücret girilmemiş, tutar hesaplanamadı.", solvedIn: "ucret" },
  WageUnreadable: { text: "Ücret kaydı okunamıyor. Kişinin sayfasından yeniden yazın.", solvedIn: "ucret" },
  PartTimeHoursMissing: { text: "Kısmi süreli çalışanın saat ücreti, kendi aylık çalışma saati yazılmadan bulunamaz. Kişinin hesap kuralına yazın.", solvedIn: "hesap-kurallari" },
  MonthlyHoursAboveSchedule: { text: "Haftalık çalışma düzeni, saat ücretinin bölündüğü aylık saatten kısa. Saat ücreti düşük çıkıyor olabilir; müşavirinize sorun." },
  MonthlyHoursBelowSchedule: { text: "Hesap kuralındaki aylık saat, haftalık çalışma düzenine göre çok küçük. Saat ücreti yüksek çıkıyor; kuralı denetleyin.", solvedIn: "hesap-kurallari" },
  RestWorkBeyondDay: { text: "Tatil gününde günlük çalışma süresi aşılmış. Aşan saat fazla çalışmadır; ayrıca yazılmadığı için hesapta yok." },
  MealDaysUnknown: { text: "Çalışılan gün belirsiz olduğu için yemek tutarı hesaplanamadı." },
  EmployeeRuleLapsed: { text: "Kişinin önceki çalışma döneminde yazılmış hesap kuralı bu dönemde sayılmıyor. Sürüyorsa bu dönem için yeniden yazın.", solvedIn: "hesap-kurallari" },
};

/** Sigorta ve vergi durumunun alanları; Excel aktarımında da bu adlarla seçilir. */
export const statusFields: Record<keyof PayrollStatusValues, string> = {
  insurance: "Sigorta durumu",
  incentive: "Teşvik kanun no",
  disability: "Engellilik derecesi",
  appliesMinimumWageExemption: "Asgari ücret istisnası",
};

export const insuranceStatuses: Record<InsuranceStatus, string> = {
  FullCoverage: "Tüm sigorta kolları",
  SupportPremium: "Emekli (sosyal güvenlik destek primi)",
  ApprenticeOrIntern: "Çırak ya da stajyer",
  Other: "Diğer",
};

export const disabilityDegrees: Record<DisabilityDegree, string> = { None: "Yok", First: "1. derece", Second: "2. derece", Third: "3. derece" };

export const exemptionAnswers: Record<"true" | "false", string> = { true: "Uygulanıyor", false: "Uygulanmıyor" };

/** `Sigorta durumu: Diğer. Teşvik kanun no: 05510 - …` Yalnız yazılanlar. @param nameIncentive Numaranın listedeki adı. */
export const describeStatus = ({ insurance, incentive, disability, appliesMinimumWageExemption: applies }: PayrollStatusValues, nameIncentive: (code: string) => string) =>
  Object.entries({
    insurance: insurance && insuranceStatuses[insurance],
    incentive: incentive && nameIncentive(incentive),
    disability: disability && disabilityDegrees[disability],
    appliesMinimumWageExemption: applies === null ? null : exemptionAnswers[`${applies}`],
  }).flatMap(([name, text]) => (text ? [`${statusFields[name as keyof PayrollStatusValues]}: ${text}`] : [])).join(". ");
