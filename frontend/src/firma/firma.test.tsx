import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import type { CompanyListItem } from "../api/companies";
import { getSession, startSession } from "../api/session";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { renderApp } from "../test/renderApp";

const ayse = sessionOf(person("ayse"));
const cinar: CompanyListItem = { id: 7, name: "Çınar Ltd.", role: "Advisor", available: true };
const defne: CompanyListItem = { id: 12, name: "Defne A.Ş.", role: "CompanyAdmin", available: true };

const serverWith = (...companies: CompanyListItem[]) =>
  fakeServer({
    "GET /firmalar": { body: companies },
    ...Object.fromEntries(companies.map(({ available, ...company }) => [
      `GET /firmalar/${company.id}`,
      available ? { body: company } : problem(503, "Firmanın verisine şu an ulaşılamıyor."),
    ])),
    "GET /firmalar/99": problem(404, "Firma bulunamadı."),
    "POST /auth/logout": { status: 204 },
  });

beforeEach(() => startSession(ayse));

test("iki sekmedeki iki firma birbirini değiştirmez, yenilenince yerinde kalır", async () => {
  serverWith(cinar, defne);
  const openTab = (id: number) => {
    const view = renderApp(`/app/f/${id}`);
    return { ...view, bar: () => within(within(view.container).getByRole("banner")) };
  };

  const first = openTab(7);
  const second = openTab(12);
  expect(await first.bar().findByText("Çınar Ltd.")).toBeInTheDocument();
  expect(await second.bar().findByText("Defne A.Ş.")).toBeInTheDocument();
  expect(first.bar().queryByText("Defne A.Ş.")).toBeNull();

  // Yenilenen sayfa adresten başka bir şey hatırlamaz.
  first.unmount();
  const reloaded = openTab(7);
  expect(await reloaded.bar().findByText("Çınar Ltd.")).toBeInTheDocument();
  expect(JSON.stringify(getSession())).not.toContain("Çınar");
});

test.each(["99", "abc", "0", "99999999999"])("erişimi olmayan firma adresi (%s) erişiminiz yok ekranını açar", async (id) => {
  serverWith(cinar, defne);
  const { address } = renderApp(`/app/f/${id}`);

  expect(await screen.findByRole("heading", { name: "Bu firmaya erişiminiz yok" })).toBeInTheDocument();
  expect(screen.getByText("ayse@ornek.test")).toBeInTheDocument();
  expect(address()).toBe(`/app/f/${id}`);
});

test("erişimi kapatılan kişi eldeki eski listeyle aynı firmaya geri gönderilmez", async () => {
  let open = true;
  fakeServer({
    "GET /firmalar": () => ({ body: open ? [defne] : [] }),
    "GET /firmalar/12": () => (open ? { body: defne } : problem(404, "Firma bulunamadı.")),
    "GET /firmalar/99": problem(404, "Firma bulunamadı."),
  });
  const { user, router } = renderApp("/app");
  await screen.findByRole("heading", { name: "Başlangıç" });

  open = false;
  await router.navigate("/app/f/99");
  await user.click(await screen.findByRole("link", { name: "Firmalarıma dön" }));

  expect(await screen.findByText("Açık bir firmanız yok")).toBeInTheDocument();
});

test("tek firması olan kişi doğrudan firmasına geçer, menüde Firmalarım görünmez", async () => {
  serverWith(defne);
  const { address } = renderApp("/app");

  expect(await screen.findByRole("heading", { name: "Başlangıç" })).toBeInTheDocument();
  expect(address()).toBe("/app/f/12");
  expect(document.title).toBe("Defne A.Ş. · Ekipzen");
  expect(screen.queryByRole("link", { name: "Firmalarım" })).toBeNull();
});

test("birden çok firması olan kişi listeden seçer", async () => {
  serverWith(cinar, defne);
  const { user, address } = renderApp("/");

  expect(await screen.findByRole("row", { name: "Çınar Ltd. Mali müşavir" })).toBeInTheDocument();
  await user.click(screen.getByRole("link", { name: "Defne A.Ş." }));

  await waitFor(() => expect(address()).toBe("/app/f/12"));
  expect(await screen.findByRole("link", { name: "Firmalarım" })).toHaveAttribute("href", "/app");
});

test("okunamayan firma gizlenmez, kişi listeyi yeniden deneyebilir", async () => {
  let open = false;
  fakeServer({ "GET /firmalar": () => ({ body: [{ ...cinar, available: open }, defne] }) });
  const { user } = renderApp("/app");

  await screen.findByText("Şu an okunamıyor");
  open = true;
  await user.click(screen.getByRole("button", { name: "Yeniden dene" }));

  await waitFor(() => expect(screen.queryByText("Şu an okunamıyor")).toBeNull());
  expect(screen.queryByRole("button", { name: "Yeniden dene" })).toBeNull();
});

test("okunamayan firma tek firma olsa da listede durur", async () => {
  serverWith({ ...cinar, available: false });
  renderApp("/app");

  expect(await screen.findByText("Şu an okunamıyor")).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Çınar Ltd." })).toBeInTheDocument();
});

test("verisine ulaşılamayan firmada da firma adı üstte durur", async () => {
  serverWith({ ...cinar, available: false }, defne);
  renderApp("/app/f/7");

  expect(await screen.findByText("Firmanın verisine şu an ulaşılamıyor.", {}, { timeout: 4000 })).toBeInTheDocument();
  expect(within(screen.getByRole("banner")).getByText("Çınar Ltd.")).toBeInTheDocument();
});

test("liste okunamazsa kişi yeniden deneyebilir", async () => {
  let broken = true;
  fakeServer({ "GET /firmalar": () => (broken ? problem(400, "Olmadı.") : { body: [] }) });
  const { user } = renderApp("/app");

  await screen.findByText("Olmadı.");
  broken = false;
  await user.click(screen.getByRole("button", { name: "Yeniden dene" }));

  expect(await screen.findByText("Açık bir firmanız yok")).toBeInTheDocument();
});

test("çıkış oturumu siler, sunucuya bildirir ve kaldığı yeri unutur", async () => {
  const server = serverWith(cinar, defne);
  const { user, router } = renderApp("/app/f/12");
  await screen.findByRole("heading", { name: "Başlangıç" });

  await user.click(screen.getByRole("button", { name: "Çıkış yap" }));

  await waitFor(() => expect(router.state.location).toMatchObject({ pathname: "/giris", state: null }));
  expect(getSession()).toBeNull();
  expect(server.sent("POST /auth/logout")).toMatchObject([{ body: { refreshToken: ayse.refreshToken } }]);
});

test("tarayıcıda başka biri girince öncekinin okuduğu firmalar görünmez", async () => {
  fakeServer({
    "GET /firmalar": ({ token }) => (token === ayse.accessToken ? { body: [cinar, defne] } : new Promise(() => undefined)),
  });
  renderApp("/app");
  await screen.findByText("Çınar Ltd.");

  await startSession(sessionOf(person("mehmet")));

  expect(await screen.findByText("Yükleniyor…")).toBeInTheDocument();
  expect(screen.queryByText("Çınar Ltd.")).toBeNull();
});

test("bilinmeyen adres sayfa bulunamadı der", async () => {
  fakeServer({});
  renderApp("/olmayan");

  expect(await screen.findByRole("heading", { name: "Sayfa bulunamadı" })).toBeInTheDocument();
});

test("menüde açık sayfa, yazı tipi sonradan gelip adlar genişlese de görünen yere getirilir", async () => {
  let width = 100;
  const observed: Element[] = [];
  let resize = () => undefined as void;
  vi.stubGlobal("ResizeObserver", class {
    constructor(callback: () => void) { resize = callback; }
    observe(element: Element) { observed.push(element); }
    disconnect() {}
  });
  vi.spyOn(HTMLElement.prototype, "offsetLeft", "get").mockImplementation(() => width * 4);
  vi.spyOn(HTMLElement.prototype, "offsetWidth", "get").mockImplementation(() => width);
  vi.spyOn(Element.prototype, "clientWidth", "get").mockReturnValue(300);
  serverWith(defne);
  renderApp("/app/f/12");
  const menu = await screen.findByRole("navigation", { name: "Firma menüsü" });

  expect(observed).toEqual(expect.arrayContaining([menu, ...menu.children]));
  resize();
  expect(menu.scrollLeft).toBe(300);
  width = 120;
  resize();
  expect(menu.scrollLeft).toBe(390);
});

test("menüye sonradan eklenen bölüm de izlenir, açık sayfa onun ittiği yerde kalmaz", async () => {
  const observed: Element[] = [];
  vi.stubGlobal("ResizeObserver", class {
    observe(element: Element) { observed.push(element); }
    disconnect() {}
  });
  let answer: (reply: { body: unknown }) => void = () => undefined;
  fakeServer({
    "GET /firmalar": { body: [defne] },
    "GET /firmalar/12": () => new Promise((resolve) => { answer = resolve; }),
  });
  renderApp("/app/f/12");
  const menu = await screen.findByRole("navigation", { name: "Firma menüsü" });
  expect(within(menu).queryByRole("link", { name: "Müşavir paneli" })).toBeNull();

  answer({ body: { ...defne, role: "Advisor" } });

  const added = (await within(menu).findByRole("link", { name: "Müşavir paneli" })).closest("nav > div");
  await waitFor(() => expect(observed).toContain(added));
});
