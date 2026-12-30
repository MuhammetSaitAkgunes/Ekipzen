import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import type { MyDocuments, MyLeave, MyLeaves } from "../api/me";
import { startSession } from "../api/session";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { addYears, formatDate, today } from "../ui/dates";
import { openFile } from "../ui/openFile";

vi.mock("../ui/openFile");

const ME = "/firmalar/12/ben";
const ayse = person("ayse", { twoFactorEnabled: false, twoFactorRequired: false });
const company = { id: 12, name: "Defne A.Ş.", role: "Employee", available: true };
const profile = { companyName: "Defne A.Ş.", firstName: "Ayşe", lastName: "Yılmaz", jobTitle: null, hireDate: "2025-01-06" };
const leave: MyLeave = {
  id: 7, version: "s7", type: "annual", startDate: "2026-11-02", endDate: "2026-11-04", status: "Pending", days: 3, note: null, message: null, canTakeBack: true,
};
const leaves = (requests: MyLeave[], extra: Partial<MyLeaves> = {}): MyLeaves => ({ available: 11, pendingDays: 0, lacksOpening: false, requests, ...extra });
const documents = (extra: Partial<MyDocuments> = {}): MyDocuments => ({ submissions: [], onFile: [], ...extra });
const sent = { id: 3, type: "health_report", expiresOn: null, fileName: "rapor.jpg", sentAtUtc: "2026-12-28T09:00:00Z", status: "Pending", message: null } as const;

const serverWith = (handlers: Parameters<typeof fakeServer>[0] = {}) => fakeServer({
  "GET /firmalar": { body: [company] },
  [`GET ${ME}`]: { body: profile },
  [`GET ${ME}/izin-turleri`]: { body: [{ code: "annual", name: "Yıllık ücretli izin", pay: "Employer", isAnnual: true }] },
  [`GET ${ME}/izinler`]: { body: leaves([]) },
  [`GET ${ME}/belge-turleri`]: { body: [
    { code: "health_report", name: "Sağlık raporu", hasExpiry: true, canSend: true },
    { code: "sgk_entry", name: "SGK işe giriş bildirgesi", hasExpiry: false, canSend: false },
  ] },
  [`GET ${ME}/belgeler`]: { body: documents() },
  ...handlers,
});

beforeEach(() => startSession(sessionOf(ayse)));

test("tek firmanın çalışanı girişte doğrudan kendi sayfasına gelir, firmanın ekranlarını görmez", async () => {
  const server = serverWith();
  const { address } = renderApp("/app");

  expect(await screen.findByText("11", { selector: ".ez-left b" })).toBeInTheDocument();
  expect(address()).toBe("/app/f/12/ben");
  expect(screen.queryByRole("link", { name: "Personel" })).toBeNull();
  expect(screen.queryByRole("link", { name: "Firmalarım" })).toBeNull();
  expect(server.calls.filter(({ path }) => path !== "/firmalar" && !path.startsWith(ME))).toHaveLength(0);
});

test("birden çok rolü olan kişi listeden seçer; yalnız çalışan olana firma listeleri sunulmaz", async () => {
  const admin = { ...company, role: "CompanyAdmin" };
  serverWith({ "GET /firmalar": { body: [admin, company] } });
  const first = renderApp("/app");
  expect((await screen.findAllByRole("link", { name: "Defne A.Ş." })).map((link) => link.getAttribute("href"))).toEqual(["/app/f/12", "/app/f/12/ben"]);
  expect(screen.getByRole("link", { name: "Eksik belgeler" })).toBeInTheDocument();
  first.unmount();

  serverWith({ "GET /firmalar": { body: [company, { ...company, id: 13, name: "Çınar Ltd." }] } });
  renderApp("/app");
  await screen.findByRole("link", { name: "Çınar Ltd." });
  expect(screen.queryByRole("link", { name: "Eksik belgeler" })).toBeNull();
});

test("izin istenir, bekleyen gün bakiyenin yanında görünür", async () => {
  const stored: MyLeave[] = [];
  const server = serverWith({
    [`GET ${ME}/izinler`]: () => ({ body: leaves(stored, { pendingDays: stored.length * 3 }) }),
    [`POST ${ME}/izinler`]: () => ({ body: (stored.push(leave), leave) }),
  });
  const { user } = renderApp("/app/f/12/ben");

  await user.click(await screen.findByRole("button", { name: "İzin iste" }));
  await user.type(screen.getByLabelText("İlk gün"), "2026-11-02");
  await user.type(screen.getByLabelText("Son gün"), "2026-11-04");
  await user.click(screen.getByRole("button", { name: "Gönder" }));

  expect(await screen.findByText(/İsteğiniz firmaya iletildi/)).toBeInTheDocument();
  expect(screen.getByText("3 gün onay bekliyor, henüz düşülmedi")).toBeInTheDocument();
  expect(server.sent(`POST ${ME}/izinler`)).toMatchObject([
    { body: { requestId: expect.any(String), leave: { type: "annual", startDate: "2026-11-02", endDate: "2026-11-04", note: null } } },
  ]);
});

test("bağlantı koparsa yinelenen istek aynı numarayı taşır", async () => {
  let reachable = false;
  const server = serverWith({
    [`POST ${ME}/izinler`]: () => {
      if (!reachable) throw new TypeError("ağ yok");
      return { body: leave };
    },
  });
  const { user } = renderApp("/app/f/12/ben");
  await user.click(await screen.findByRole("button", { name: "İzin iste" }));
  await user.type(screen.getByLabelText("İlk gün"), "2026-11-02");
  await user.type(screen.getByLabelText("Son gün"), "2026-11-04");
  await user.click(screen.getByRole("button", { name: "Gönder" }));
  expect(await screen.findByText(/ikinci bir talep açılmaz/)).toBeInTheDocument();

  reachable = true;
  await user.click(screen.getByRole("button", { name: "Gönder" }));

  await screen.findByText(/İsteğiniz firmaya iletildi/);
  const [first, second] = server.sent(`POST ${ME}/izinler`).map(({ body }) => (body as { requestId: string }).requestId);
  expect(second).toBe(first);
});

test("bekleyen istek geri alınır; firmanın kararı ve açıklaması görünür", async () => {
  let status: MyLeave["status"] = "Pending";
  const rejected: MyLeave = { ...leave, id: 6, startDate: "2026-10-05", endDate: "2026-10-05", status: "Rejected", canTakeBack: false, message: "O hafta sayım var." };
  const server = serverWith({
    [`GET ${ME}/izinler`]: () => ({ body: leaves([{ ...leave, status, canTakeBack: status === "Pending" }, rejected]) }),
    [`POST ${ME}/izinler/7/geri-al`]: () => ((status = "Cancelled"), { body: { ...leave, status } }),
  });
  const { user } = renderApp("/app/f/12/ben");

  expect(await screen.findByText("O hafta sayım var.")).toHaveTextContent("Firmanın açıklaması: O hafta sayım var.");
  await user.click(screen.getByRole("button", { name: /^Geri al: 2 Kasım/ }));

  expect(await screen.findByText("İptal edildi")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: /^Geri al/ })).toBeNull();
  expect(server.sent(`POST ${ME}/izinler/7/geri-al`)).toMatchObject([{ body: { version: "s7" } }]);
});

test("firma arada karar verdiyse kişi güncel durumu görür", async () => {
  let status: MyLeave["status"] = "Pending";
  serverWith({
    [`GET ${ME}/izinler`]: () => ({ body: leaves([{ ...leave, status, canTakeBack: status === "Pending" }]) }),
    [`POST ${ME}/izinler/7/geri-al`]: () => ((status = "Approved"), problem(409, "Talep siz bakarken değişti.")),
  });
  const { user } = renderApp("/app/f/12/ben");

  await user.click(await screen.findByRole("button", { name: /^Geri al/ }));
  await user.click(await screen.findByRole("button", { name: "Güncel durumu göster" }));

  expect(await screen.findByText("Onaylandı")).toBeInTheDocument();
});

test("belge gönderilir: yalnız gönderebildiği türler sorulur, durumu listede görünür", async () => {
  const stored: MyDocuments["submissions"] = [];
  const server = serverWith({
    [`GET ${ME}/belgeler`]: () => ({ body: documents({ submissions: stored }) }),
    [`POST ${ME}/belgeler`]: () => ({ body: (stored.push(sent), sent) }),
  });
  const { user } = renderApp("/app/f/12/ben/belgeler");

  await user.click(await screen.findByRole("button", { name: "Belge gönder" }));
  expect(within(screen.getByLabelText("Belge türü")).queryByText("SGK işe giriş bildirgesi")).toBeNull();
  await user.selectOptions(screen.getByLabelText("Belge türü"), "Sağlık raporu");
  await user.click(screen.getByRole("button", { name: "Gönder" }));
  expect(await screen.findByText("Fotoğraf çekin ya da dosya seçin.")).toBeInTheDocument();

  expect(screen.getByLabelText("Fotoğraf çek")).toHaveAttribute("capture", "environment");
  await user.upload(screen.getByLabelText("Dosya seç"), new File(["%PDF-"], "rapor.pdf", { type: "application/pdf" }));
  expect(await screen.findByText("Seçilen: rapor.pdf")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Gönder" }));

  expect(await screen.findByText("Firma bakacak")).toBeInTheDocument();
  const [form] = server.sent(`POST ${ME}/belgeler`).map(({ body }) => Object.fromEntries(body as FormData));
  expect(form).toMatchObject({ type: "health_report", expiresOn: "", requestId: expect.any(String), file: expect.objectContaining({ name: "rapor.pdf" }) });
});

test("ikinci fotoğraf hazırlanırken ilki gönderilemez", async () => {
  let finish = () => {};
  const picture = { width: 10, height: 10, close: () => {} };
  vi.stubGlobal("createImageBitmap", vi.fn(() => new Promise((resolve) => (finish = () => resolve(picture)))));
  const server = serverWith({ [`POST ${ME}/belgeler`]: { body: sent } });
  const { user } = renderApp("/app/f/12/ben/belgeler");
  await user.click(await screen.findByRole("button", { name: "Belge gönder" }));
  await user.selectOptions(screen.getByLabelText("Belge türü"), "Sağlık raporu");
  await user.upload(screen.getByLabelText("Dosya seç"), new File(["%PDF-"], "ilk.pdf", { type: "application/pdf" }));
  await screen.findByText("Seçilen: ilk.pdf");

  await user.upload(screen.getByLabelText("Fotoğraf çek"), new File(["x"], "ikinci.jpg", { type: "image/jpeg" }));

  expect(screen.queryByText("Seçilen: ilk.pdf")).toBeNull();
  expect(screen.getByRole("button", { name: "Gönder" })).toBeDisabled();
  finish();
  await screen.findByText("Seçilen: ikinci.jpg");
  await user.click(screen.getByRole("button", { name: "Gönder" }));
  await waitFor(() => expect(server.sent(`POST ${ME}/belgeler`)).toHaveLength(1));
  const [form] = server.sent(`POST ${ME}/belgeler`).map(({ body }) => Object.fromEntries(body as FormData));
  expect(form).toMatchObject({ file: expect.objectContaining({ name: "ikinci.jpg" }) });
});

test("girişi kapatılan çalışan firmasına yönlendirilir", async () => {
  serverWith({ [`GET ${ME}`]: () => problem(404, "Firma bulunamadı.") });
  renderApp("/app/f/12/ben");

  expect(await screen.findByText(/gerekiyorsa firmanıza başvurun/)).toBeInTheDocument();
});

test("kabul edilmeyen belge nedeniyle görünür, bekleyen geri alınır, dosyadaki belge açılır", async () => {
  let pending = true;
  const rejected = { ...sent, id: 2, status: "Rejected", message: "Fotoğraf okunmuyor." } as const;
  serverWith({
    [`GET ${ME}/belgeler`]: () => ({ body: documents({
      submissions: pending ? [sent, rejected] : [rejected],
      onFile: [{ id: 40, type: "sgk_entry", expiresOn: null, filedAtUtc: "2026-12-01T09:00:00Z" }],
    }) }),
    [`POST ${ME}/belgeler/3/geri-al`]: () => ((pending = false), { status: 204 }),
  });
  const { user } = renderApp("/app/f/12/ben/belgeler");

  expect(await screen.findByText("Fotoğraf okunmuyor.")).toHaveTextContent("Firmanın açıklaması: Fotoğraf okunmuyor.");
  await user.click(screen.getByRole("button", { name: "Geri al" }));
  await waitFor(() => expect(screen.queryByText("Firma bakacak")).toBeNull());

  await user.click(within(screen.getByRole("group", { name: "SGK işe giriş bildirgesi" })).getByRole("button", { name: "Aç" }));
  expect(openFile).toHaveBeenCalledWith(expect.any(Function), "SGK işe giriş bildirgesi");
});

test("girişi kapatılan çalışan erişiminiz yok ekranını görür", async () => {
  serverWith({ [`GET ${ME}`]: problem(404, "Firma bulunamadı.") });
  renderApp("/app/f/12/ben");

  expect(await screen.findByRole("heading", { name: "Bu firmaya erişiminiz yok" })).toBeInTheDocument();
});

test("iki adımlı giriş çalışana önerilir, zorlanmaz; vazgeçen kaldığı yere döner", async () => {
  serverWith();
  const { user, address } = renderApp("/app/f/12/ben/belgeler");

  await user.click(await screen.findByRole("link", { name: "Girişi kodla koru: iki adımlı girişi kur" }));
  expect(address()).toBe("/app/iki-adimli-giris");
  expect(screen.getByText(/İsteğe bağlı/)).toBeInTheDocument();
  await user.click(screen.getByRole("link", { name: "Şimdi değil" }));

  expect(address()).toBe("/app/f/12/ben/belgeler");
});

test("hesap sonradan yetkili olduysa sunucu kurulum ister, kişi kuruluma gelir", async () => {
  serverWith({ [`GET ${ME}`]: problem(403, "Devam etmek için önce iki adımlı girişi kurun.", { code: "two_factor_setup_required" }) });
  const { address } = renderApp("/app/f/12/ben");

  await waitFor(() => expect(address()).toBe("/app/iki-adimli-giris"));
  expect(screen.queryByText("Şimdi değil")).toBeNull();
});

const november = { month: "2026-11-01", approvedAtUtc: "2026-12-03T07:30:00Z" };
const myPayslip = {
  ...november, premiumDays: 30, earnings: [{ kind: "Wage", amount: 45_000 }], grossPay: 45_000, premiumBase: 45_000, employeePremium: 6_300, employeeUnemployment: 450,
  taxBase: 38_250, cumulativeTaxBase: 420_750, appliesMinimumWageExemption: true, incomeTaxExemption: 5_615.1, incomeTax: 4_712.4, stampTax: 90.85, netPay: 33_446.75, garnishmentTotal: 0,
  otherDeductions: 0, amountPayable: 33_446.75,
};

test("çalışan yalnız onaylanan aylarını görür, en yenisi açık gelir", async () => {
  serverWith({
    [`GET ${ME}/bordrolar`]: { body: [november, { ...november, month: "2026-10-01" }] },
    [`GET ${ME}/bordrolar/2026-11-01`]: { body: myPayslip },
    [`GET ${ME}/bordrolar/2026-10-01`]: { body: { ...myPayslip, month: "2026-10-01", amountPayable: 30_000, appliesMinimumWageExemption: false, incomeTaxExemption: 0 } },
  });
  const { user } = renderApp("/app/f/12/ben");
  await user.click(await screen.findByRole("link", { name: "Bordrolarım" }));

  const open = within(await screen.findByRole("region", { name: "Kasım 2026" }));
  expect(open.getByRole("row", { name: "Net ödenen 33.446,75 TL" })).toBeInTheDocument();
  expect(open.queryByText("İcra ve nafaka kesintisi")).toBeNull();
  expect(open.queryByText(/istisnası bu işyerinde uygulanmadı/)).toBeNull();
  await user.click(screen.getByRole("button", { name: "Ekim 2026" }));
  const october = within(await screen.findByRole("region", { name: "Ekim 2026" }));
  expect(october.getByRole("row", { name: "Net ödenen 30.000,00 TL" })).toBeInTheDocument();
  expect(october.getByText(/istisnası bu işyerinde uygulanmadı/)).toBeInTheDocument();
});

test("onaylanmış ay yoksa söylenir; onayı bu sırada düşen ayın tutarı gösterilmez", async () => {
  serverWith({ [`GET ${ME}/bordrolar`]: { body: [] } });
  const first = renderApp("/app/f/12/ben/bordrolar");
  expect(await screen.findByText("Henüz bordro yok")).toBeInTheDocument();
  first.unmount();

  serverWith({ [`GET ${ME}/bordrolar`]: { body: [november] }, [`GET ${ME}/bordrolar/2026-11-01`]: problem(404, "Bu ayın bordrosu yok.") });
  renderApp("/app/f/12/ben/bordrolar");
  expect(await screen.findByText(/onayı geri alındı/)).toBeInTheDocument();
});

test("kalan izin gün gün çizilir, bekleyen günler ayrı; hakkı doğmamış kişiye ilk tarihi yazar", async () => {
  serverWith({ [`GET ${ME}/izinler`]: { body: leaves([], { available: 5, pendingDays: 2 }) } });
  const earned = renderApp("/app/f/12/ben");
  await screen.findByText("2 gün onay bekliyor, henüz düşülmedi");
  expect(earned.container.querySelectorAll(".ez-days i")).toHaveLength(5);
  expect(earned.container.querySelectorAll(".ez-days i.is-wait")).toHaveLength(2);
  expect(screen.queryByText(/İlk izin hakkınız/)).toBeNull();
  earned.unmount();

  serverWith({
    [`GET ${ME}`]: { body: { ...profile, hireDate: today() } },
    [`GET ${ME}/izinler`]: { body: leaves([], { available: 0 }) },
  });
  renderApp("/app/f/12/ben");
  expect(await screen.findByText(`İlk izin hakkınız en geç ${formatDate(addYears(today(), 1))}`)).toBeInTheDocument();
});
