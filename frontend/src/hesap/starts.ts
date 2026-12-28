import type { PayTerm, PayrollStatuses, Rehire } from "../api/pay";
import { formatMonth } from "../puantaj/month";
import { formatDate, today } from "../ui/dates";

/**
 * İlk kayıt yılın başından, sonrakiler bu aydan başlar diye önerilir. Kişi bundan sonra yeniden işe alındıysa yeni dönemin
 * başı önerilir; daha eski bir tarih önceki döneme yazılırdı.
 * @param periodStart Süren dönemin ilk kaydının başlayabildiği gün; ilk dönemde boş.
 */
export const suggestStart = (hasEarlier: boolean, periodStart = "") => {
  const month = `${hasEarlier ? today().slice(0, 7) : `${today().slice(0, 4)}-01`}-01`;
  return month > periodStart ? month : periodStart;
};

export const startsMidMonth = (day: string) => !day.endsWith("-01");

/** `Aralık 2026`; yeniden işe giriş gününden başlıyorsa `11 Aralık 2026`. */
export const formatStart = (day: string) => (startsMidMonth(day) ? formatDate(day) : formatMonth(day.slice(0, 7)));

/** Dönemin ilk kaydının başladığı gün: giriş ayının başı, o ayın başı önceki döneminse giriş günü. */
export const firstStart = ({ hiredOn, termsFrom }: Rehire) => (startsMidMonth(termsFrom) ? hiredOn : termsFrom);

/** O ayda çıkıp yeniden girilen dönemler, en yenisi önce. Böyle bir ayın her döneminin kendi kaydı vardır. */
export const rehiresWithin = (rehires: Rehire[], day: string) =>
  rehires.filter(({ termsFrom }) => startsMidMonth(termsFrom) && termsFrom.slice(0, 7) === day.slice(0, 7));

/** O gün geçerli kayıt. Önceki dönemin kaydı sonrakinde geçerli değildir. */
export const inForceOn = ({ rehires, statuses }: PayrollStatuses, day: string) => {
  const from = rehires.find(({ termsFrom }) => termsFrom <= day)?.termsFrom ?? "";
  return statuses.find(({ effectiveFrom }: PayTerm) => from <= effectiveFrom && effectiveFrom <= day);
};
