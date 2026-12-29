import { useQueryClient } from "@tanstack/react-query";
import { useRef, useState } from "react";
import { ApiError, isOutcomeUnknown } from "../api/client";
import { reloadPanel, reloadPreview, saveWhatsAppNumber, sendReminder, useReminderPreview, type PanelCompany, type ReminderPreview, type ReminderResult } from "../api/reminders";
import { Button } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { FormError, useSubmit } from "../ui/form";
import { Loaded } from "../ui/Loaded";
import { describeEmails, describeReminder } from "./labels";
import { NumberForm } from "./NumberForm";
import { openTab } from "./whatsAppTab";

/** @property isOpened WhatsApp sekmesi açıldı; tarayıcı engellediyse ya da kişi kapattıysa `false`. */
type Sent = ReminderResult & { isOpened: boolean };

/** Firmaya gidecek hatırlatma: metni, kime gideceği ve gönderme. */
export function ReminderDialog({ company, onClose }: { company: PanelCompany; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const preview = useReminderPreview(company.id);
  const [sent, setSent] = useState<Sent>();

  return (
    <Dialog ref={dialog} title={`${company.name}: hatırlatma`} onClose={onClose}>
      {sent
        ? <Outcome sent={sent} />
        : <Loaded query={preview}>{(data) => <Draft companyId={company.id} preview={data} onSent={setSent} />}</Loaded>}
      <div className="ez-actions"><Button variant="secondary" onClick={() => dialog.current?.close()}>Kapat</Button></div>
    </Dialog>
  );
}

type DraftProps = { companyId: number; preview: ReminderPreview; onSent: (sent: Sent) => void };

function Draft({ companyId, preview, onSent }: DraftProps) {
  const queryClient = useQueryClient();
  const [numberText, setNumberText] = useState<string>();
  const { recipients, whatsAppNumber, whatsAppVersion, fingerprint, lastReminder, omittedFromWhatsApp } = preview;

  /** Başkası numarayı değiştirmiş ya da hatırlatmış olabilir; hatanın yanında güncel hali görünmeli. */
  const refreshed = async <T,>(work: Promise<T>) => {
    try {
      return await work;
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) await reloadPreview(queryClient, companyId);
      throw error;
    }
  };

  const send = useSend(whatsAppNumber !== null, (requestId) => refreshed(sendReminder(companyId, requestId, fingerprint!)));
  const { busy, error, submit } = useSubmit(async () => {
    onSent(await send(fingerprint!));
    await reloadPanel(queryClient);
  });

  const save = async (number: string) => {
    await refreshed(saveWhatsAppNumber(companyId, number, whatsAppVersion));
    await reloadPreview(queryClient, companyId);
  };

  return (
    <>
      {lastReminder && <p className="ez-hint">Son hatırlatma: {describeReminder(lastReminder)}.</p>}
      <p>{describeRecipients(preview)}</p>
      <NumberForm number={whatsAppNumber} text={numberText} setText={setNumberText} save={save} />
      {omittedFromWhatsApp > 0 && <p className="ez-hint">Liste uzun: WhatsApp mesajı kısaltılır, {omittedFromWhatsApp} belge orada yalnız sayıyla yazar.</p>}
      <FormError error={error} />
      {recipients.length > 0 && error && isOutcomeUnknown(error) && <p className="ez-hint">E-postanın gidip gitmediği bilinmiyor. Yeniden basarsanız ikinci kez gitmez.</p>}
      {fingerprint
        ? <Letter preview={preview} busy={busy} isEditingNumber={numberText !== undefined} onSend={() => void submit()} />
        : <p className="ez-hint">{recipients.length > 0 || whatsAppNumber ? "Bu firmadan beklenen bir şey yok." : "Hatırlatmak için WhatsApp numarası ekleyin ya da yetkilinin girişini yapmasını bekleyin."}</p>}
    </>
  );
}

type LetterProps = { preview: ReminderPreview; busy: boolean; isEditingNumber: boolean; onSend: () => void };

/** Gidecek metin ve gönderme. Kaydedilmemiş numara varken gönderilmez: WhatsApp eskisine açılırdı. */
function Letter({ preview: { text, recipients, whatsAppNumber }, busy, isEditingNumber, onSend }: LetterProps) {
  return (
    <>
      <pre className="ez-letter" aria-label="Gidecek metin">{text}</pre>
      <div className="ez-actions">
        <Button disabled={busy || isEditingNumber} onClick={onSend}>{busy ? "Gönderiliyor…" : actionOf(recipients.length > 0, whatsAppNumber !== null)}</Button>
      </div>
      {isEditingNumber && <p className="ez-hint">Göndermeden önce numarayı kaydedin ya da vazgeçin.</p>}
    </>
  );
}

/** Sekmeyi tıklama anında açar, gönderir, sonra sekmeyi WhatsApp'a götürür. Hata olursa boş sekme kapanır. */
function useSend(hasWhatsApp: boolean, send: (requestId: string) => Promise<ReminderResult>) {
  // Yanıtı gelmeyen gönderim aynı numarayla yinelenir; metin değiştiyse bu yeni bir gönderimdir.
  const attempt = useRef<{ requestId: string; fingerprint: string }>(undefined);
  return async (fingerprint: string): Promise<Sent> => {
    if (attempt.current?.fingerprint !== fingerprint) attempt.current = { requestId: crypto.randomUUID(), fingerprint };
    const tab = hasWhatsApp ? openTab() : null;
    let isOpened = false;
    try {
      const result = await send(attempt.current.requestId);
      isOpened = result.whatsAppLink !== null && (tab?.go(result.whatsAppLink) ?? false);
      return { ...result, isOpened };
    } finally {
      if (!isOpened) tab?.close();
    }
  };
}

const describeRecipients = ({ recipients, hasInvitedAdmin }: ReminderPreview) => {
  if (recipients.length > 0) return `E-posta: ${recipients.map(({ name, email }) => `${name} (${email})`).join(", ")}`;
  return hasInvitedAdmin
    ? "E-posta gitmez: firma yetkilisi davet edildi ama henüz girişini yapmadı."
    : "E-posta gitmez: firmanın girişi açık bir yetkilisi yok.";
};

const actionOf = (hasEmail: boolean, hasWhatsApp: boolean) => {
  if (hasEmail && hasWhatsApp) return "E-postayı gönder ve WhatsApp'ı aç";
  return hasEmail ? "E-postayı gönder" : "WhatsApp'ı aç";
};

function Outcome({ sent: { reminder, whatsAppLink, isOpened } }: { sent: Sent }) {
  const isEmailed = reminder.emailsSent === reminder.recipients;
  const emails = describeEmails(reminder);
  return (
    <div className="ez-form" role="status">
      <p className={isEmailed ? "ez-notice" : "ez-form-warning"}>{emails.charAt(0).toLocaleUpperCase("tr-TR")}{emails.slice(1)}.</p>
      {reminder.hasWhatsApp && <p>{describeWhatsApp(whatsAppLink, isOpened)}</p>}
      {whatsAppLink && <p><a href={whatsAppLink} target="_blank" rel="noopener noreferrer">{isOpened ? "WhatsApp'ı yeniden aç" : "WhatsApp'ı aç"}</a></p>}
    </div>
  );
}

const describeWhatsApp = (link: string | null, isOpened: boolean) => {
  if (!link) return "Beklenenler bu arada değişti. WhatsApp için bu pencereyi kapatıp hatırlatmayı yeniden açın.";
  return isOpened
    ? "WhatsApp açıldı. Mesaj, siz orada Gönder'e basınca gider."
    : "Tarayıcı WhatsApp sekmesini açmadı. Aşağıdaki bağlantıya basın, mesajı orada siz gönderin.";
};
