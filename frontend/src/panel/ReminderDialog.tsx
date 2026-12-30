import { useQueryClient } from "@tanstack/react-query";
import { useRef, useState, type ReactNode } from "react";
import { ApiError, isOutcomeUnknown } from "../api/client";
import { reloadPanel, reloadPreview, saveWhatsAppNumber, sendReminder, useReminderPreview, type PanelCompany, type ReminderChannel, type ReminderPreview, type ReminderResult } from "../api/reminders";
import { Button, ExternalLink } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { FormError, useSubmit } from "../ui/form";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { endSentence } from "../ui/text";
import { describeEmails, describeReminder } from "./labels";
import { NumberForm } from "./NumberForm";
import { openTab } from "./whatsAppTab";

/** @property isOpened WhatsApp sekmesi açıldı; tarayıcı engellediyse ya da kişi kapattıysa `false`. */
type Sent = ReminderResult & { isOpened: boolean };

const titles: Record<ReminderChannel, string> = { Email: "e-postayla", WhatsApp: "WhatsApp'tan" };

/** Firmaya tek yoldan hatırlatma: gidecek metin, kime gideceği ve gönderme. */
export function ReminderDialog({ company, channel, onClose }: { company: PanelCompany; channel: ReminderChannel; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const preview = useReminderPreview(company.id);
  const [sent, setSent] = useState<Sent>();
  const Draft = channel === "Email" ? EmailDraft : WhatsAppDraft;

  return (
    <Dialog ref={dialog} icon={channel === "Email" ? "mail" : "chat"} title={<>{company.name}: <span className="ez-nowrap">{titles[channel]}</span> hatırlatma</>} onClose={onClose}>
      {sent
        ? <Outcome sent={sent} />
        : <Loaded query={preview}>{(data) => <Draft companyId={company.id} preview={data} onSent={setSent} />}</Loaded>}
      <div className="ez-actions"><Button variant="quiet" onClick={() => dialog.current?.close()}>Kapat</Button></div>
    </Dialog>
  );
}

type DraftProps = { companyId: number; preview: ReminderPreview; onSent: (sent: Sent) => void };

function EmailDraft({ companyId, preview, onSent }: DraftProps) {
  const { text, recipients, hasInvitedAdmin, fingerprint } = preview.email;
  const { busy, error, submit } = useSend(companyId, "Email", fingerprint, onSent);
  return (
    <Letter
      preview={preview}
      text={text}
      error={error}
      unreachable="Hatırlatmak için yetkilinin girişini yapmasını bekleyin ya da WhatsApp'ı kullanın."
      action={fingerprint && <Button icon="mail" disabled={busy} onClick={() => void submit()}>{busy ? "Gönderiliyor…" : "E-postayı gönder"}</Button>}
    >
      <p>{describeRecipients(recipients, hasInvitedAdmin)}</p>
      {error && isOutcomeUnknown(error) && <p className="ez-meta">E-postanın gidip gitmediği bilinmiyor. Yeniden basarsanız ikinci kez gitmez.</p>}
    </Letter>
  );
}

function WhatsAppDraft({ companyId, preview, onSent }: DraftProps) {
  const queryClient = useQueryClient();
  const refreshed = useRefresh(companyId);
  const [numberText, setNumberText] = useState<string>();
  const { text, omitted, number, version, fingerprint } = preview.whatsApp;
  const { busy, error, submit } = useSend(companyId, "WhatsApp", fingerprint, onSent);
  const isEditing = numberText !== undefined;

  const save = async (value: string) => {
    await refreshed(saveWhatsAppNumber(companyId, value, version));
    await reloadPreview(queryClient, companyId);
  };

  return (
    <Letter
      preview={preview}
      text={text}
      error={error}
      unreachable="Hatırlatmak için firmanın WhatsApp numarasını ekleyin."
      // Kaydedilmemiş numara varken açılmaz: WhatsApp eskisine giderdi.
      action={fingerprint && <Button icon="chat" disabled={busy || isEditing} onClick={() => void submit()}>{busy ? "Açılıyor…" : "WhatsApp'ı aç"}</Button>}
    >
      <NumberForm number={number} text={numberText} setText={setNumberText} save={save} />
      {isEditing && fingerprint && <p className="ez-meta">WhatsApp'ı açmadan önce numarayı kaydedin ya da vazgeçin.</p>}
      {omitted > 0 && <p className="ez-meta">Liste uzun: mesaj kısaltıldı, {omitted} belge yalnız sayıyla yazıyor. E-postada liste tamdır.</p>}
    </Letter>
  );
}

type LetterProps = { preview: ReminderPreview; text: string | null; error: ApiError | undefined; unreachable: string; action: ReactNode; children: ReactNode };

/** İki yolun ortak görünümü: son hatırlatma, kime gideceği, gidecek metin ve düğmesi. Düğme yoksa nedeni yazar. */
const Letter = ({ preview: { lastReminder, concernsCompany }, text, error, unreachable, action, children }: LetterProps) => (
  <>
    {lastReminder && <p className="ez-meta">Son hatırlatma: {endSentence(describeReminder(lastReminder))}</p>}
    {children}
    <FormError error={error} />
    {action
      ? <><pre className="ez-letter" aria-label="Gidecek metin">{text}</pre><div className="ez-actions">{action}</div></>
      : <p className="ez-meta">{concernsCompany ? unreachable : "Bu firmadan beklenen bir şey yok."}</p>}
  </>
);

/** Başkası numarayı değiştirmiş ya da hatırlatmış olabilir; hatanın yanında güncel hali görünmeli. */
function useRefresh(companyId: number) {
  const queryClient = useQueryClient();
  return async <T,>(work: Promise<T>) => {
    try {
      return await work;
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) await reloadPreview(queryClient, companyId);
      throw error;
    }
  };
}

/** WhatsApp'ta sekmeyi tıklama anında açar, yanıt gelince oraya götürür; hata olursa boş sekme kapanır. */
function useSend(companyId: number, channel: ReminderChannel, fingerprint: string | null, onSent: (sent: Sent) => void) {
  const queryClient = useQueryClient();
  const refreshed = useRefresh(companyId);
  // Yanıtı gelmeyen gönderim aynı numarayla yinelenir; metin değiştiyse bu yeni bir gönderimdir.
  const attempt = useRef<{ requestId: string; fingerprint: string }>(undefined);

  const send = async (shown: string): Promise<Sent> => {
    if (attempt.current?.fingerprint !== shown) attempt.current = { requestId: crypto.randomUUID(), fingerprint: shown };
    const tab = channel === "WhatsApp" ? openTab() : null;
    let isOpened = false;
    try {
      const result = await refreshed(sendReminder(companyId, channel, attempt.current.requestId, shown));
      isOpened = result.whatsAppLink !== null && (tab?.go(result.whatsAppLink) ?? false);
      return { ...result, isOpened };
    } finally {
      if (!isOpened) tab?.close();
    }
  };

  return useSubmit(async () => {
    onSent(await send(fingerprint!));
    await reloadPanel(queryClient);
  });
}

const describeRecipients = (recipients: ReminderPreview["email"]["recipients"], hasInvitedAdmin: boolean) => {
  if (recipients.length > 0) return `E-posta: ${recipients.map(({ name, email }) => `${name} (${email})`).join(", ")}`;
  return hasInvitedAdmin
    ? "E-posta gitmez: firma yetkilisi davet edildi ama henüz girişini yapmadı."
    : "E-posta gitmez: firmanın girişi açık bir yetkilisi yok.";
};

function Outcome({ sent: { reminder, whatsAppLink, isOpened } }: { sent: Sent }) {
  if (!reminder.hasWhatsApp) {
    const emails = describeEmails(reminder);
    return (
      <Notice tone={reminder.emailsSent === reminder.recipients ? "success" : "warning"} role="status">
        <p>{emails.charAt(0).toLocaleUpperCase("tr-TR")}{emails.slice(1)}.</p>
      </Notice>
    );
  }
  return (
    <div className="ez-form" role="status">
      <p>{describeWhatsApp(whatsAppLink, isOpened)}</p>
      {whatsAppLink && <div className="ez-actions"><ExternalLink icon="chat" variant={isOpened ? "soft" : "primary"} href={whatsAppLink}>{isOpened ? "WhatsApp'ı yeniden aç" : "WhatsApp'ı aç"}</ExternalLink></div>}
    </div>
  );
}

const describeWhatsApp = (link: string | null, isOpened: boolean) => {
  if (!link) return "Beklenenler bu arada değişti. Bu pencereyi kapatıp hatırlatmayı yeniden açın.";
  return isOpened
    ? "WhatsApp açıldı. Mesaj, siz orada Gönder'e basınca gider."
    : "Tarayıcı WhatsApp sekmesini açmadı. Aşağıdaki bağlantıya basın, mesajı orada siz gönderin.";
};
