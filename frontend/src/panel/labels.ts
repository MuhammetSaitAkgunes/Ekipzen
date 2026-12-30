import type { AwaitedMonth, AwaitedPayroll, Reminder } from "../api/reminders";
import { formatMonth } from "../puantaj/month";
import { formatMoment, formatShortDay, today } from "../ui/dates";

/** `2026-11-01` → `2026-11` */
export const monthOf = ({ month }: { month: string }) => month.slice(0, 7);

/** `Kasım`; bu yılın ayı değilse `Kasım 2026`. */
export const shortMonth = (awaited: { month: string }) => {
  const name = formatMonth(monthOf(awaited));
  return awaited.month.startsWith(today().slice(0, 4)) ? name.split(" ")[0]! : name;
};

export const describeMonth = (awaited: AwaitedMonth) => `${formatMonth(monthOf(awaited))} kapanışını aç${awaited.isReopened ? ", yeniden açıldı" : ""}`;

export const describePayroll = (awaited: AwaitedPayroll) => `${formatMonth(monthOf(awaited))} bordrosunu aç${awaited.canBeCalculated ? "" : ", tutarları henüz kesinleşmedi"}`;

/** Yalnız gerçekten giden e-posta "gönderildi" sayılır. */
export function describeEmails({ recipients, emailsSent, emailsFailed }: Reminder) {
  if (recipients === 0) return "e-posta gitmedi";
  if (emailsSent === recipients) return recipients === 1 ? "e-posta gönderildi" : `e-posta ${recipients} yetkiliye gönderildi`;
  const counts = [[emailsSent, "gönderildi"], [emailsFailed, "gönderilemedi"], [recipients - emailsSent - emailsFailed, "sonucu bilinmiyor"]] as const;
  return `e-posta: ${counts.filter(([count]) => count > 0).map(([count, outcome]) => (recipients === 1 ? outcome : `${count} ${outcome}`)).join(", ")}`;
}

/** Mesajı müşavir WhatsApp'ta kendisi gönderir; Ekipzen yalnız hazırladığını bilir. */
export const describeOutcome = (reminder: Reminder) =>
  [
    (reminder.recipients > 0 || !reminder.hasWhatsApp) && describeEmails(reminder),
    reminder.hasWhatsApp && "WhatsApp mesajı hazırlandı",
  ].filter(Boolean).join(", ");

const describeBy = (reminder: Reminder, when: string) => `${when}, ${reminder.remindedBy ?? "kendiliğinden"}: ${describeOutcome(reminder)}`;

export const describeReminder = (reminder: Reminder) => describeBy(reminder, formatMoment(reminder.remindedAtUtc));

export const describeReminderShortly = (reminder: Reminder) => describeBy(reminder, formatShortDay(reminder.remindedAtUtc));

/** `905320000001` → `+90 532 000 00 01` */
export const formatPhone = (number: string) =>
  `+${number.replace(/^90(\d{3})(\d{3})(\d{2})(\d{2})$/, "90 $1 $2 $3 $4")}`;
