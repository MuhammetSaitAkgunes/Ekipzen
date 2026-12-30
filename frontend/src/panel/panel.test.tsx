import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import type { PanelCompany, PanelStatus, Reminder, ReminderPreview, ReminderResult } from "../api/reminders";
import { startSession } from "../api/session";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { renderApp } from "../test/renderApp";
import { formatPhone } from "./labels";

const ADDRESS = "/app/musavir-paneli";
const LINK = "https://wa.me/905320000001?text=Merhaba";

const calm: PanelStatus = { months: [], expired: 0, missing: 0, payrolls: [], concernsCompany: false, lastReminder: null };
const cinar: PanelCompany = {
  id: 7, name: "Çınar Ltd.",
  status: {
    months: [{ month: "2026-10-01", isReopened: true }, { month: "2026-11-01", isReopened: false }],
    expired: 1, missing: 3, payrolls: [], concernsCompany: true, lastReminder: null,
  },
};
const defne: PanelCompany = { id: 12, name: "Defne A.Ş.", status: { ...calm, payrolls: [{ month: "2026-11-01", canBeCalculated: true }, { month: "2027-01-01", canBeCalculated: false }] } };
const kapali: PanelCompany = { id: 9, name: "Kapalı Ltd.", status: null };

const emailed: Reminder = { remindedAtUtc: "2026-12-29T09:00:00Z", remindedBy: "Mehmet Kaya", recipients: 1, emailsSent: 1, emailsFailed: 0, hasWhatsApp: false };
const prepared: Reminder = { ...emailed, recipients: 0, emailsSent: 0, hasWhatsApp: true };
const preview: ReminderPreview = {
  concernsCompany: true,
  email: {
    text: "Merhaba,\n\n- Uydurma Kişi: Kimlik fotokopisi, İş sözleşmesi", recipients: [{ name: "Ayşe Yılmaz", email: "ayse@ornek.test" }],
    hasInvitedAdmin: false, fingerprint: "ozet-e",
  },
  whatsApp: { text: "Merhaba,\n\n- Uydurma Kişi: Kimlik fotokopisi", omitted: 0, number: "905320000001", version: "AAE=", fingerprint: "ozet-w" },
  lastReminder: null,
};
const result: ReminderResult = { reminder: prepared, whatsAppLink: LINK };
const emailResult: ReminderResult = { reminder: emailed, whatsAppLink: null };

/** Tarayıcının açtığı sekmenin yerini tutar. */
const fakeTab = () => {
  const tab = { closed: false, document: document.implementation.createHTMLDocument(), location: { replace: vi.fn<(address: string) => void>() }, close: vi.fn<() => void>() };
  const open = vi.spyOn(window, "open").mockReturnValue(tab as unknown as Window);
  return { tab, open };
};

type Send = Parameters<typeof fakeServer>[0][string];

const openDialog = async (button: string, title: string, extra: Partial<ReminderPreview>, send: Send) => {
  const server = fakeServer({
    "GET /musavir-paneli": { body: [cinar] },
    "GET /firmalar/7/hatirlatma": { body: { ...preview, ...extra } },
    "POST /firmalar/7/hatirlatma": send,
  });
  const view = renderApp(ADDRESS);
  await view.user.click(await screen.findByRole("button", { name: button }));
  const dialog = within(await screen.findByRole("dialog", { name: `Çınar Ltd.: ${title}` }));
  await waitFor(() => expect(dialog.queryByText("Yükleniyor…")).toBeNull());
  return { ...server, ...view, dialog };
};

const openEmail = (email: Partial<ReminderPreview["email"]> = {}, send: Send = { body: emailResult }, extra: Partial<ReminderPreview> = {}) =>
  openDialog("E-postayla hatırlat", "e-postayla hatırlatma", { email: { ...preview.email, ...email }, ...extra }, send);

const openWhatsApp = (whatsApp: Partial<ReminderPreview["whatsApp"]> = {}, send: Send = { body: result }) =>
  openDialog("WhatsApp'tan hatırlat", "WhatsApp'tan hatırlatma", { whatsApp: { ...preview.whatsApp, ...whatsApp } }, send);

beforeEach(() => startSession(sessionOf(person("mehmet"))));

test("her firmanın neyi beklediği, sunucunun sırasıyla tek listede görünür", async () => {
  fakeServer({ "GET /musavir-paneli": { body: [cinar, defne, kapali] } });
  renderApp(ADDRESS);

  const rows = (await screen.findAllByRole("row")).slice(1);
  expect(rows.map((row) => within(row).getAllByRole("link")[0]!.textContent)).toEqual(["Çınar Ltd.", "Defne A.Ş.", "Kapalı Ltd."]);
  const [first, second, third] = rows.map((row) => within(row));
  expect(first!.getByRole("link", { name: "Ekim 2026 (yeniden açıldı)" })).toHaveAttribute("href", "/app/f/7/ay-kapanisi?ay=2026-10");
  expect(first!.getByRole("link", { name: "3 eksik" })).toHaveAttribute("href", "/app/f/7/eksik-belgeler");
  expect(first!.getByText("1 süresi dolmuş")).toBeInTheDocument();
  expect(second!.getByRole("link", { name: "Kasım 2026" })).toHaveAttribute("href", "/app/f/12/bordro?ay=2026-11");
  expect(second!.getByRole("link", { name: "Ocak 2027 (tutarları henüz kesinleşmedi)" })).toBeInTheDocument();
  expect(third!.getByText("Şu an okunamıyor")).toBeInTheDocument();
  expect(third!.queryByRole("button")).toBeNull();
  expect(screen.getByText(/durumu bilinmeyenler: Kapalı Ltd\./)).toBeInTheDocument();
});

test("e-posta düğmesi yalnız e-postayı yollar, WhatsApp açılmaz", async () => {
  const { open } = fakeTab();
  const { dialog, user, sent } = await openEmail();
  expect(dialog.getByLabelText("Gidecek metin")).toHaveTextContent("Uydurma Kişi: Kimlik fotokopisi, İş sözleşmesi");
  expect(dialog.getByText("E-posta: Ayşe Yılmaz (ayse@ornek.test)")).toBeInTheDocument();
  expect(dialog.queryByText(/WhatsApp/, { selector: "p" })).toBeNull();

  await user.click(dialog.getByRole("button", { name: "E-postayı gönder" }));

  expect(await dialog.findByText("E-posta gönderildi.")).toHaveClass("ez-notice");
  expect(open).not.toHaveBeenCalled();
  expect(dialog.queryByRole("button", { name: "E-postayı gönder" })).toBeNull();
  expect(sent("POST /firmalar/7/hatirlatma").map(({ body }) => body)).toEqual([{ requestId: expect.any(String), channel: "Email", fingerprint: "ozet-e" }]);
  await waitFor(() => expect(sent("GET /musavir-paneli")).toHaveLength(2));
});

test("WhatsApp düğmesi e-postadan söz etmez, tıklama anında açılan sekmeyi WhatsApp'a götürür", async () => {
  const { tab, open } = fakeTab();
  let answer: (value: { body: ReminderResult }) => void = () => undefined;
  const { dialog, user, sent } = await openWhatsApp({}, () => new Promise((resolve) => { answer = resolve; }));
  expect(dialog.getByLabelText("Gidecek metin").textContent).toBe(preview.whatsApp.text);
  expect(dialog.queryByText(/ayse@ornek\.test/)).toBeNull();

  await user.click(dialog.getByRole("button", { name: "WhatsApp'ı aç" }));
  // Sunucu yanıtlamadan açılmazsa tarayıcı engeller.
  expect(open).toHaveBeenCalledOnce();
  expect(tab.location.replace).not.toHaveBeenCalled();
  expect(dialog.getByRole("button", { name: "Açılıyor…" })).toBeDisabled();
  answer({ body: result });

  expect(await dialog.findByText(/WhatsApp açıldı\. Mesaj, siz orada Gönder'e basınca gider/)).toBeInTheDocument();
  expect(tab.location.replace).toHaveBeenCalledExactlyOnceWith(LINK);
  expect(dialog.queryByText(/e-posta/i)).toBeNull();
  expect(sent("POST /firmalar/7/hatirlatma").map(({ body }) => body)).toEqual([{ requestId: expect.any(String), channel: "WhatsApp", fingerprint: "ozet-w" }]);
});

test("tarayıcı sekmeyi engellerse 'açıldı' denmez, bağlantı verilir", async () => {
  vi.spyOn(window, "open").mockReturnValue(null);
  const { dialog, user } = await openWhatsApp();

  await user.click(dialog.getByRole("button", { name: "WhatsApp'ı aç" }));

  expect(await dialog.findByText(/Tarayıcı WhatsApp sekmesini açmadı/)).toBeInTheDocument();
  expect(dialog.queryByText(/WhatsApp açıldı/)).toBeNull();
  expect(dialog.getByRole("link", { name: "WhatsApp'ı aç" })).toHaveAttribute("href", LINK);
});

test("gitmeyen e-posta 'gönderildi' diye söylenmez", async () => {
  const { dialog, user } = await openEmail({}, { body: { ...emailResult, reminder: { ...emailed, recipients: 3, emailsSent: 1, emailsFailed: 1 } } });

  await user.click(dialog.getByRole("button", { name: "E-postayı gönder" }));

  expect(await dialog.findByText("E-posta: 1 gönderildi, 1 gönderilemedi, 1 sonucu bilinmiyor.")).toHaveClass("ez-form-warning");
});

test("başka bir hatırlatma yapıldıysa gönderilmez, boş sekme kapanır, güncel hali okunur", async () => {
  const { tab } = fakeTab();
  const { dialog, user, sent } = await openWhatsApp({}, problem(409, "Siz bakarken değişti.", { code: "record_changed" }));

  await user.click(dialog.getByRole("button", { name: "WhatsApp'ı aç" }));

  expect(await dialog.findByRole("alert")).toHaveTextContent("Siz bakarken değişti.");
  expect(tab.close).toHaveBeenCalledOnce();
  expect(tab.location.replace).not.toHaveBeenCalled();
  expect(sent("GET /firmalar/7/hatirlatma")).toHaveLength(2);
});

test("yanıtı gelmeyen gönderim aynı numarayla yinelenir", async () => {
  let broken = true;
  const { dialog, user, sent } = await openEmail({}, () => (broken ? problem(500, "Internal") : { body: emailResult }));
  await user.click(dialog.getByRole("button", { name: "E-postayı gönder" }));
  expect(await dialog.findByText(/Yeniden basarsanız ikinci kez gitmez/)).toBeInTheDocument();

  broken = false;
  await user.click(dialog.getByRole("button", { name: "E-postayı gönder" }));

  expect(await dialog.findByText("E-posta gönderildi.")).toBeInTheDocument();
  const [first, second] = sent("POST /firmalar/7/hatirlatma").map(({ body }) => (body as { requestId: string }).requestId);
  expect(second).toBe(first);
});

test("WhatsApp'ta yanıt gelmezse e-postadan söz edilmez", async () => {
  fakeTab();
  const { dialog, user } = await openWhatsApp({}, problem(500, "Internal"));

  await user.click(dialog.getByRole("button", { name: "WhatsApp'ı aç" }));

  expect(await dialog.findByRole("alert")).toBeInTheDocument();
  expect(dialog.queryByText(/gidip gitmediği/)).toBeNull();
});

test("ulaşılamayan yolda düğme yerine nedeni yazar", async () => {
  const email = await openEmail({ recipients: [], hasInvitedAdmin: true, fingerprint: null });
  expect(email.dialog.getByText(/davet edildi ama henüz girişini yapmadı/)).toBeInTheDocument();
  expect(email.dialog.getByText(/yetkilinin girişini yapmasını bekleyin/)).toBeInTheDocument();
  expect(email.dialog.queryByRole("button", { name: "E-postayı gönder" })).toBeNull();
  email.unmount();

  const whatsApp = await openWhatsApp({ text: null, number: null, version: null, fingerprint: null });
  expect(whatsApp.dialog.getByText("Hatırlatmak için firmanın WhatsApp numarasını ekleyin.")).toBeInTheDocument();
  expect(whatsApp.dialog.getByRole("button", { name: "Numara ekle" })).toBeInTheDocument();
  expect(whatsApp.dialog.queryByRole("button", { name: "WhatsApp'ı aç" })).toBeNull();
});

test("beklenen bir şey yoksa ve mesaj kısaldıysa söylenir, son hatırlatma görünür", async () => {
  const quiet = await openEmail({ fingerprint: null }, undefined, { concernsCompany: false, lastReminder: { ...emailed, remindedBy: null } });
  expect(quiet.dialog.getByText("Bu firmadan beklenen bir şey yok.")).toBeInTheDocument();
  expect(quiet.dialog.getByText("Son hatırlatma: 29 Aralık 2026 12:00, kendiliğinden: e-posta gönderildi.")).toBeInTheDocument();
  quiet.unmount();

  const long = await openWhatsApp({ omitted: 340 });
  expect(long.dialog.getByText(/340 belge yalnız sayıyla yazıyor/)).toBeInTheDocument();
});

test("numara pencerede değiştirilir; okunamayan numaranın nedeni kutunun altında yazar", async () => {
  let number = "905320000001";
  const server = fakeServer({
    "GET /musavir-paneli": { body: [cinar] },
    "GET /firmalar/7/hatirlatma": () => ({ body: { ...preview, whatsApp: { ...preview.whatsApp, number } } }),
    "PUT /firmalar/7/hatirlatma/whatsapp-numarasi": ({ body }) => {
      if ((body as { number: string }).number === "12") return problem(400, "Doğrulama hatası.", { errors: { Number: ["Numara okunamadı."] } });
      number = "905320000002";
      return { status: 204 };
    },
  });
  const { user } = renderApp(ADDRESS);
  await user.click(await screen.findByRole("button", { name: "WhatsApp'tan hatırlat" }));
  await user.click(await screen.findByRole("button", { name: "Değiştir" }));
  const input = screen.getByLabelText("Firmanın WhatsApp numarası");
  expect(input).toHaveValue("+90 532 000 00 01");
  // Kaydedilmemiş numara varken gönderilse WhatsApp eskisine açılırdı.
  const send = screen.getByRole("button", { name: "WhatsApp'ı aç" });
  expect(send).toBeDisabled();
  expect(screen.getByText("WhatsApp'ı açmadan önce numarayı kaydedin ya da vazgeçin.")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Vazgeç" }));
  expect(send).toBeEnabled();
  await user.click(screen.getByRole("button", { name: "Değiştir" }));

  await user.clear(screen.getByLabelText("Firmanın WhatsApp numarası"));
  await user.type(screen.getByLabelText("Firmanın WhatsApp numarası"), "12");
  await user.click(screen.getByRole("button", { name: "Numarayı kaydet" }));
  expect(await screen.findByText("Numara okunamadı.")).toBeInTheDocument();
  await user.clear(screen.getByLabelText("Firmanın WhatsApp numarası"));
  await user.type(screen.getByLabelText("Firmanın WhatsApp numarası"), "0532 000 00 02");
  await user.click(screen.getByRole("button", { name: "Numarayı kaydet" }));

  expect(await screen.findByText(/\+90 532 000 00 02/)).toBeInTheDocument();
  expect(send).toBeEnabled();
  expect(server.sent("PUT /firmalar/7/hatirlatma/whatsapp-numarasi").at(-1)!.body).toEqual({ number: "0532 000 00 02", version: "AAE=" });
});

test("panele yalnız müşavir yönlendirilir", async () => {
  const asRole = (role: string) => ({
    "GET /firmalar": { body: [{ id: 7, name: "Çınar Ltd.", role, available: true }, { id: 12, name: "Defne A.Ş.", role, available: true }] },
    "GET /firmalar/7": { body: { id: 7, name: "Çınar Ltd.", role } },
    "GET /musavir-paneli": { body: [cinar] },
  });
  fakeServer(asRole("CompanyAdmin"));
  const admin = renderApp("/app");
  expect(await screen.findByRole("link", { name: "Eksik belgeler" })).toBeInTheDocument();
  expect(screen.queryByRole("link", { name: "Müşavir paneli" })).toBeNull();
  admin.unmount();

  fakeServer(asRole("Advisor"));
  const { user, router, address } = renderApp("/app/f/7");
  const menu = within(await screen.findByRole("navigation", { name: "Firma menüsü" }));
  expect(await menu.findByRole("link", { name: "Müşavir paneli" })).toHaveAttribute("href", ADDRESS);
  await router.navigate("/app");
  await screen.findByRole("heading", { name: "Firmalarım" });
  await user.click(await screen.findByRole("link", { name: "Müşavir paneli" }));
  await waitFor(() => expect(address()).toBe(ADDRESS));
});

test("yabancı numara gruplanmadan, artı işaretiyle yazılır", () => {
  expect(formatPhone("491510000001")).toBe("+491510000001");
});
