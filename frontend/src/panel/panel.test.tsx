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

const reminder: Reminder = { remindedAtUtc: "2026-12-29T09:00:00Z", remindedBy: "Mehmet Kaya", recipients: 1, emailsSent: 1, emailsFailed: 0, hasWhatsApp: true };
const preview: ReminderPreview = {
  text: "Merhaba,\n\n- Uydurma Kişi: Kimlik fotokopisi", omittedFromWhatsApp: 0, recipients: [{ name: "Ayşe Yılmaz", email: "ayse@ornek.test" }],
  hasInvitedAdmin: false, whatsAppNumber: "905320000001", whatsAppVersion: "AAE=", fingerprint: "ozet-1", lastReminder: null,
};
const result: ReminderResult = { reminder, whatsAppLink: LINK };

/** Tarayıcının açtığı sekmenin yerini tutar. */
const fakeTab = () => {
  const tab = { closed: false, document: document.implementation.createHTMLDocument(), location: { replace: vi.fn<(address: string) => void>() }, close: vi.fn<() => void>() };
  const open = vi.spyOn(window, "open").mockReturnValue(tab as unknown as Window);
  return { tab, open };
};

const openDialog = async (extra: Partial<ReminderPreview> = {}, send: Parameters<typeof fakeServer>[0][string] = { body: result }) => {
  const server = fakeServer({
    "GET /musavir-paneli": { body: [cinar] },
    "GET /firmalar/7/hatirlatma": { body: { ...preview, ...extra } },
    "POST /firmalar/7/hatirlatma": send,
  });
  const view = renderApp(ADDRESS);
  await view.user.click(await screen.findByRole("button", { name: "Hatırlat" }));
  const dialog = within(await screen.findByRole("dialog", { name: "Çınar Ltd.: hatırlatma" }));
  await dialog.findByText(/^E-posta/, { selector: "p" });
  return { ...server, ...view, dialog };
};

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

test("tek düğme e-postayı yollar ve tıklama anında açılan sekmeyi WhatsApp'a götürür", async () => {
  const { tab, open } = fakeTab();
  let answer: (value: { body: ReminderResult }) => void = () => undefined;
  const { dialog, user, sent } = await openDialog({}, () => new Promise((resolve) => { answer = resolve; }));
  expect(dialog.getByLabelText("Gidecek metin")).toHaveTextContent("Uydurma Kişi: Kimlik fotokopisi");
  expect(dialog.getByText("E-posta: Ayşe Yılmaz (ayse@ornek.test)")).toBeInTheDocument();

  await user.click(dialog.getByRole("button", { name: "E-postayı gönder ve WhatsApp'ı aç" }));
  // Sunucu yanıtlamadan açılmazsa tarayıcı engeller.
  expect(open).toHaveBeenCalledOnce();
  expect(tab.location.replace).not.toHaveBeenCalled();
  expect(dialog.getByRole("button", { name: "Gönderiliyor…" })).toBeDisabled();
  answer({ body: result });

  expect(await dialog.findByText("E-posta gönderildi.")).toBeInTheDocument();
  expect(tab.location.replace).toHaveBeenCalledExactlyOnceWith(LINK);
  expect(dialog.getByText(/WhatsApp açıldı\. Mesaj, siz orada Gönder'e basınca gider/)).toBeInTheDocument();
  expect(dialog.queryByRole("button", { name: /E-postayı gönder/ })).toBeNull();
  expect(sent("POST /firmalar/7/hatirlatma").map(({ body }) => body)).toEqual([{ requestId: expect.any(String), fingerprint: "ozet-1" }]);
  await waitFor(() => expect(sent("GET /musavir-paneli")).toHaveLength(2));
});

test("tarayıcı sekmeyi engellerse 'açıldı' denmez, bağlantı verilir", async () => {
  vi.spyOn(window, "open").mockReturnValue(null);
  const { dialog, user } = await openDialog();

  await user.click(dialog.getByRole("button", { name: "E-postayı gönder ve WhatsApp'ı aç" }));

  expect(await dialog.findByText(/Tarayıcı WhatsApp sekmesini açmadı/)).toBeInTheDocument();
  expect(dialog.queryByText(/WhatsApp açıldı/)).toBeNull();
  expect(dialog.getByRole("link", { name: "WhatsApp'ı aç" })).toHaveAttribute("href", LINK);
});

test("gitmeyen e-posta 'gönderildi' diye söylenmez, WhatsApp yine açılır", async () => {
  const { tab } = fakeTab();
  const { dialog, user } = await openDialog({}, { body: { ...result, reminder: { ...reminder, recipients: 3, emailsSent: 1, emailsFailed: 1 } } });

  await user.click(dialog.getByRole("button", { name: "E-postayı gönder ve WhatsApp'ı aç" }));

  expect(await dialog.findByText("E-posta: 1 gönderildi, 1 gönderilemedi, 1 sonucu bilinmiyor.")).toHaveClass("ez-form-warning");
  expect(tab.location.replace).toHaveBeenCalledOnce();
});

test("başkası hatırlattıysa gönderilmez, boş sekme kapanır, güncel hali okunur", async () => {
  const { tab } = fakeTab();
  const { dialog, user, sent } = await openDialog({}, problem(409, "Siz bakarken değişti.", { code: "record_changed" }));

  await user.click(dialog.getByRole("button", { name: "E-postayı gönder ve WhatsApp'ı aç" }));

  expect(await dialog.findByRole("alert")).toHaveTextContent("Siz bakarken değişti.");
  expect(tab.close).toHaveBeenCalledOnce();
  expect(tab.location.replace).not.toHaveBeenCalled();
  expect(sent("GET /firmalar/7/hatirlatma")).toHaveLength(2);
});

test("yanıtı gelmeyen gönderim aynı numarayla yinelenir", async () => {
  fakeTab();
  let broken = true;
  const { dialog, user, sent } = await openDialog({}, () => (broken ? problem(500, "Internal") : { body: result }));
  await user.click(dialog.getByRole("button", { name: "E-postayı gönder ve WhatsApp'ı aç" }));
  expect(await dialog.findByText(/Yeniden basarsanız ikinci kez gitmez/)).toBeInTheDocument();

  broken = false;
  await user.click(dialog.getByRole("button", { name: "E-postayı gönder ve WhatsApp'ı aç" }));

  expect(await dialog.findByText("E-posta gönderildi.")).toBeInTheDocument();
  const [first, second] = sent("POST /firmalar/7/hatirlatma").map(({ body }) => (body as { requestId: string }).requestId);
  expect(second).toBe(first);
});

test("numara yoksa yalnız e-posta gider, sekme açılmaz", async () => {
  const { open } = fakeTab();
  const { dialog, user } = await openDialog({ whatsAppNumber: null, whatsAppVersion: null }, { body: { reminder: { ...reminder, hasWhatsApp: false }, whatsAppLink: null } });

  await user.click(dialog.getByRole("button", { name: "E-postayı gönder" }));

  expect(await dialog.findByText("E-posta gönderildi.")).toBeInTheDocument();
  expect(open).not.toHaveBeenCalled();
  expect(dialog.queryByText(/WhatsApp/)).toBeNull();
});

test("girişini yapmamış yetkiliye e-posta gitmeyeceği söylenir; numara da yoksa gönderilemez", async () => {
  const { dialog } = await openDialog({ recipients: [], hasInvitedAdmin: true, whatsAppNumber: null, whatsAppVersion: null, fingerprint: null });

  expect(dialog.getByText(/davet edildi ama henüz girişini yapmadı/)).toBeInTheDocument();
  expect(dialog.getByText(/WhatsApp numarası ekleyin/)).toBeInTheDocument();
  expect(dialog.queryByRole("button", { name: /gönder|aç$/i })).toBeNull();
});

test("girişini yapmamış yetkilide yalnız WhatsApp açılır", async () => {
  const { tab } = fakeTab();
  const { dialog, user } = await openDialog({ recipients: [] }, { body: { ...result, reminder: { ...reminder, recipients: 0, emailsSent: 0 } } });

  await user.click(dialog.getByRole("button", { name: "WhatsApp'ı aç" }));

  expect(await dialog.findByText("E-posta gitmedi.")).toBeInTheDocument();
  expect(tab.location.replace).toHaveBeenCalledOnce();
});

test("alıcı yokken yanıt gelmezse e-postadan söz edilmez", async () => {
  fakeTab();
  const { dialog, user } = await openDialog({ recipients: [] }, problem(500, "Internal"));

  await user.click(dialog.getByRole("button", { name: "WhatsApp'ı aç" }));

  expect(await dialog.findByRole("alert")).toBeInTheDocument();
  expect(dialog.queryByText(/gidip gitmediği/)).toBeNull();
});

test("beklenen bir şey yoksa ve liste kısaldıysa söylenir, son hatırlatma görünür", async () => {
  const quiet = await openDialog({ fingerprint: null, lastReminder: reminder });
  expect(quiet.dialog.getByText("Bu firmadan beklenen bir şey yok.")).toBeInTheDocument();
  expect(quiet.dialog.getByText(/29 Aralık 2026 12:00, Mehmet Kaya: e-posta gönderildi, WhatsApp mesajı hazırlandı/)).toBeInTheDocument();
  quiet.unmount();

  const long = await openDialog({ omittedFromWhatsApp: 340 });
  expect(long.dialog.getByText(/340 belge orada yalnız sayıyla yazar/)).toBeInTheDocument();
});

test("numara pencerede değiştirilir; okunamayan numaranın nedeni kutunun altında yazar", async () => {
  let number = "905320000001";
  const server = fakeServer({
    "GET /musavir-paneli": { body: [cinar] },
    "GET /firmalar/7/hatirlatma": () => ({ body: { ...preview, whatsAppNumber: number } }),
    "PUT /firmalar/7/hatirlatma/whatsapp-numarasi": ({ body }) => {
      if ((body as { number: string }).number === "12") return problem(400, "Doğrulama hatası.", { errors: { Number: ["Numara okunamadı."] } });
      number = "905320000002";
      return { status: 204 };
    },
  });
  const { user } = renderApp(ADDRESS);
  await user.click(await screen.findByRole("button", { name: "Hatırlat" }));
  await user.click(await screen.findByRole("button", { name: "Değiştir" }));
  const input = screen.getByLabelText("Firmanın WhatsApp numarası");
  expect(input).toHaveValue("+90 532 000 00 01");
  // Kaydedilmemiş numara varken gönderilse WhatsApp eskisine açılırdı.
  const send = screen.getByRole("button", { name: "E-postayı gönder ve WhatsApp'ı aç" });
  expect(send).toBeDisabled();
  expect(screen.getByText("Göndermeden önce numarayı kaydedin ya da vazgeçin.")).toBeInTheDocument();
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
