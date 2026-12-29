import { useQuery, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";

/** @property month Ayın ilk günü. @property isReopened Kapatılmış, sonra geri açılmış. */
export type AwaitedMonth = { month: string; isReopened: boolean };
/** @property canBeCalculated `false` ise ayın kanuni tutarları kesinleşmedi; bordro henüz onaylanamaz. */
export type AwaitedPayroll = { month: string; canBeCalculated: boolean };

/**
 * Yapılmış bir hatırlatma.
 * @property remindedBy Elle hatırlatan müşavir; `null` ise kendiliğinden gitmiştir.
 * @property recipients E-postanın gideceği yetkili sayısı; gönderilen ve gönderilemeyenin dışında kalanın sonucu bilinmiyor.
 * @property hasWhatsApp WhatsApp metni hazırlandı; gönderilip gönderilmediğini Ekipzen bilmez.
 */
export type Reminder = {
  remindedAtUtc: string; remindedBy: string | null; recipients: number; emailsSent: number; emailsFailed: number; hasWhatsApp: boolean;
};

/** @property concernsCompany Firmaya hatırlatılacak bir şey var; bordro onayı firmadan beklenmez. */
export type PanelStatus = {
  months: AwaitedMonth[]; expired: number; missing: number; payrolls: AwaitedPayroll[]; concernsCompany: boolean;
  lastReminder: Reminder | null;
};

/** @property status `null` ise firma şu an okunamıyor. */
export type PanelCompany = { id: number; name: string; status: PanelStatus | null };

/** Elle hatırlatmanın yolu; her biri kendi düğmesinden gider. */
export type ReminderChannel = "Email" | "WhatsApp";

/**
 * Şimdi gönderilse gidecek hatırlatma, iki yolun her biri için olduğu gibi. `fingerprint` gönderme isteğiyle geri gider;
 * hatırlatılacak bir şey yoksa ya da o yoldan ulaşılamıyorsa `null`.
 * @property email.hasInvitedAdmin Davet edilmiş ama girişini yapmamış yetkili var; ona e-posta gitmez.
 * @property whatsApp.text Numara yazılmamışsa `null`. @property whatsApp.omitted Metne sığmayan belge sayısı.
 */
export type ReminderPreview = {
  concernsCompany: boolean;
  email: { text: string; recipients: { name: string; email: string }[]; hasInvitedAdmin: boolean; fingerprint: string | null };
  whatsApp: { text: string | null; omitted: number; number: string | null; version: string | null; fingerprint: string | null };
  lastReminder: Reminder | null;
};

export type ReminderResult = { reminder: Reminder; whatsAppLink: string | null };

const panelKey = ["advisor-panel"];
const previewKey = (companyId: number) => ["reminder", companyId];
const root = (companyId: number) => `/firmalar/${companyId}/hatirlatma`;

/** Kişinin müşaviri olduğu firmalar, acil olan önce. */
export const useAdvisorPanel = () =>
  useQuery({
    queryKey: panelKey,
    queryFn: ({ signal }) => apiFetch<PanelCompany[]>("/musavir-paneli", { signal }),
    // Beklenen işler başka ekranlarda tamamlanır; panele her dönüşte yeniden okunur.
    staleTime: 0,
  });

export const useReminderPreview = (companyId: number) =>
  useQuery({
    queryKey: previewKey(companyId),
    queryFn: ({ signal }) => apiFetch<ReminderPreview>(root(companyId), { signal }),
    // Pencere açıkken metin kendiliğinden değişmez: kişi okuduğunu gönderir, sonucu bilinmeyen gönderim aynı özetle yinelenir.
    staleTime: Infinity,
    gcTime: 0,
    refetchOnReconnect: false,
  });

/** @param requestId Gönderim başına bir kez üretilir; yinelenen istek ikinci bir e-posta çıkarmaz. */
export const sendReminder = (companyId: number, channel: ReminderChannel, requestId: string, fingerprint: string) =>
  apiFetch<ReminderResult>(root(companyId), { method: "POST", body: { requestId, channel, fingerprint } });

/** @param number Boşsa kayıtlı numara silinir. */
export const saveWhatsAppNumber = (companyId: number, number: string, version: string | null) =>
  apiFetch<void>(`${root(companyId)}/whatsapp-numarasi`, { method: "PUT", body: { number, version } });

export const reloadPreview = (client: QueryClient, companyId: number) =>
  client.invalidateQueries({ queryKey: previewKey(companyId) });

export const reloadPanel = (client: QueryClient) => client.invalidateQueries({ queryKey: panelKey });
