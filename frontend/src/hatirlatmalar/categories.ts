import type { ReminderCategory } from "../api/reminderSettings";
import type { IconName } from "../ui/Icon";

/** Hatırlatma türleri, ekrandaki sırasıyla. Günleri sunucu belirler (`ReminderSchedule`, `ExpirySchedule`). */
export const categories: { code: ReminderCategory; name: string; icon: IconName; to: string; when: string }[] = [
  { code: "MonthClosing", name: "Ay kapanışı", icon: "moon", to: "Firmaya:", when: "ay bitince, sonra ay kapanana kadar haftada bir." },
  {
    code: "DocumentExpiry", name: "Belge süresi", icon: "hourglass", to: "Firmaya:",
    when: "son tarihe 30 gün kala, 7 gün kala ve tarih geçince; çalışanın ve belgenin adıyla. Size haftalık iletinizde yalnız sayısı gelir.",
  },
  { code: "MissingDocuments", name: "Eksik belge", icon: "missing", to: "Firmaya:", when: "zorunlu belgeler tamamlanana kadar haftada bir." },
  { code: "PayrollApproval", name: "Bordro onayı", icon: "pay", to: "Size:", when: "firma ayı kapatınca, sonra siz onaylayana kadar haftada bir; bekleyen bütün firmalar aynı e-postada." },
];

export const nameOf = (code: ReminderCategory) => categories.find((category) => category.code === code)!.name;
