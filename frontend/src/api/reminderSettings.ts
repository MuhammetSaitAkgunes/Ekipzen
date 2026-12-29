import { useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { Reminder } from "./reminders";

export type ReminderCategory = "MonthClosing" | "DocumentExpiry" | "MissingDocuments" | "PayrollApproval";

/**
 * Müşavirin bir firmadaki seçimleri.
 * @property available `false` ise firma şu an okunamıyor. @property muted Yalnız bu firmada kapattıkları.
 * @property mutedByOthers Firmanın öteki müşavirlerinin kapattıkları; bunlar firmaya gitmez.
 */
export type ReminderCompany = {
  id: number; name: string; available: boolean; muted: ReminderCategory[]; mutedByOthers: { category: ReminderCategory; advisorName: string }[];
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

const toggled = (muted: ReminderCategory[], category: ReminderCategory, isOn: boolean) =>
  isOn ? muted.filter((item) => item !== category) : [...muted, category];

/** Seçimi kaydeder ve ekranda gösterir. @returns `companyId` verilmezse bütün firmalar için. */
export function useChooseReminder() {
  const queryClient = useQueryClient();
  return async (category: ReminderCategory, isOn: boolean, companyId?: number) => {
    // Kayıttan önce başlamış bir okuma, eski seçimi geri getirmesin.
    await queryClient.cancelQueries({ queryKey: settingsKey });
    await apiFetch<void>(companyId === undefined ? "/hatirlatmalar/secim" : `/firmalar/${companyId}/hatirlatma/secim`, {
      method: "PUT", body: { category, isOn },
    });
    queryClient.setQueryData<ReminderSettings>(settingsKey, (settings) => settings && (companyId === undefined
      ? { ...settings, muted: toggled(settings.muted, category, isOn) }
      : {
          ...settings,
          companies: settings.companies.map((company) =>
            company.id === companyId ? { ...company, muted: toggled(company.muted, category, isOn) } : company),
        }));
  };
}
