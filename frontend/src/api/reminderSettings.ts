import { useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { Reminder } from "./reminders";

export type ReminderCategory = "MonthClosing" | "DocumentExpiry" | "MissingDocuments" | "PayrollApproval";

/**
 * Müşavirin bir firmadaki seçimleri.
 * @property available `false` ise firma şu an okunamıyor. @property hasRecipient Girişini yapmış firma yetkilisi var mı?
 * @property muted Yalnız bu firmada kapattıkları.
 * @property mutedByOthers Firmanın öteki müşavirlerinin kapattıkları; bunlar firmaya gitmez.
 */
export type ReminderCompany = {
  id: number; name: string; available: boolean; hasRecipient: boolean; muted: ReminderCategory[];
  mutedByOthers: { category: ReminderCategory; advisorName: string }[];
};

/** @property categories Elle yapılanda boştur, o beklenen her şeyi yazar. @property isToCompany Değilse kişinin kendisine gitmiştir. */
export type ReminderRecord = {
  companyId: number; companyName: string; categories: ReminderCategory[]; isToCompany: boolean; reminder: Reminder;
};

/** @property muted Bütün firmalarda kapalı olanlar. @property history Giden hatırlatmalar, yeniden eskiye. */
export type ReminderSettings = { muted: ReminderCategory[]; companies: ReminderCompany[]; historyDays: number; history: ReminderRecord[] };

const settingsKey = ["reminder-settings"];

export const useReminderSettings = () =>
  useQuery({
    queryKey: settingsKey,
    queryFn: ({ signal }) => apiFetch<ReminderSettings>("/hatirlatmalar", { signal }),
    // Hatırlatmalar kendiliğinden gider, seçimleri öteki müşavir de değiştirir; sayfaya her dönüşte yeniden okunur.
    staleTime: 0,
  });

/** @property companyId Verilmezse bütün firmalar için. */
export type ReminderChoice = { category: ReminderCategory; isOn: boolean; companyId?: number };

const toggled = (muted: ReminderCategory[], { category, isOn }: ReminderChoice) =>
  [...muted.filter((item) => item !== category), ...(isOn ? [] : [category])];

/** Seçim yapılınca ekranın görüneceği hal. */
export const withChoice = (settings: ReminderSettings, choice: ReminderChoice): ReminderSettings =>
  choice.companyId === undefined
    ? { ...settings, muted: toggled(settings.muted, choice) }
    : {
        ...settings,
        companies: settings.companies.map((company) =>
          company.id === choice.companyId ? { ...company, muted: toggled(company.muted, choice) } : company),
      };

/** Seçimi kaydeder ve okunmuş ayarlara işler. */
export function useSaveReminderChoice() {
  const queryClient = useQueryClient();
  return async (choice: ReminderChoice) => {
    const { category, isOn, companyId } = choice;
    // Kayıttan önce başlamış bir okuma, eski seçimi geri getirmesin.
    await queryClient.cancelQueries({ queryKey: settingsKey });
    await apiFetch<void>(companyId === undefined ? "/hatirlatmalar/secim" : `/firmalar/${companyId}/hatirlatma/secim`, {
      method: "PUT", body: { category, isOn },
    });
    queryClient.setQueryData<ReminderSettings>(settingsKey, (settings) => settings && withChoice(settings, choice));
  };
}
