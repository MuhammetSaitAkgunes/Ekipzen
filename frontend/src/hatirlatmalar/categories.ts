import type { ReminderCategory } from "../api/reminderSettings";

/** Hatırlatma türleri, ekrandaki sırasıyla. Günleri sunucu belirler (`ReminderSchedule`, `ExpirySchedule`). */
export const categories: { code: ReminderCategory; name: string; to: string; when: string }[] = [
  { code: "MonthClosing", name: "Ay kapanışı", to: "Firmaya:", when: "ay bitince, sonra ay kapanana kadar haftada bir." },
  {
    code: "DocumentExpiry", name: "Belge süresi", to: "Firmaya:",
    when: "son tarihe 30 gün kala, 7 gün kala ve tarih geçince; çalışanın ve belgenin adıyla. Size haftalık iletinizde yalnız sayısı gelir.",
  },
  { code: "MissingDocuments", name: "Eksik belge", to: "Firmaya:", when: "zorunlu belgeler tamamlanana kadar haftada bir." },
  { code: "PayrollApproval", name: "Bordro onayı", to: "Size:", when: "firma ayı kapatınca, sonra siz onaylayana kadar haftada bir; bekleyen bütün firmalar aynı e-postada." },
];

export const nameOf = (code: ReminderCategory) => categories.find((category) => category.code === code)!.name;
