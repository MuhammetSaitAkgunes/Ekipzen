import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import type { Role } from "../api/companies";
import type { DocumentOpening } from "../api/documentOpenings";
import { startSession } from "../api/session";
import { cardSections } from "../personel/fields";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, sessionOf } from "../test/server";

const LIST = "GET /firmalar/12/belge-erisimleri?page=1";
const byAdvisor: DocumentOpening = {
  id: 8, openedAtUtc: "2026-12-28T21:15:00Z", role: "Advisor", name: "Mehmet Kaya", email: "mehmet@ornek.test", employeeId: 5,
  firstName: "Ayşe", lastName: "Yılmaz", type: "health_report", addedAtUtc: "2026-12-20T09:00:00Z", isSubmission: false,
};
const byOwner: DocumentOpening = { ...byAdvisor, id: 7, role: "Employee", name: null, email: "ayse@ornek.test", isSubmission: true };
const empty = Object.fromEntries(cardSections.flatMap((s) => s.fields).map((f) => [f.name, null]));

const pageOf = (items: DocumentOpening[], total = items.length, page = 1) => ({ body: { items, total, page, pageSize: 25 } });

const serverWith = (handlers: Parameters<typeof fakeServer>[0], role: Role = "CompanyAdmin") => fakeServer({
  "GET /firmalar": { body: [] },
  "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role } },
  "GET /firmalar/12/personel/5": { body: { id: 5, version: "AAE=", employee: { ...empty, firstName: "Ayşe", lastName: "Yılmaz" }, pastEmployments: [] } },
  "GET /firmalar/12/belge-turleri": {
    body: [{ code: "health", name: "Sağlık", types: [{ code: "health_report", name: "Sağlık raporu", requirement: "Always", hasExpiry: true }] }],
  },
  ...handlers,
});

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("yetkili kimin, kimin hangi belgesini ne zaman açtığını görür", async () => {
  serverWith({ [LIST]: pageOf([byAdvisor, byOwner]) });
  renderApp("/app/f/12/belge-erisimleri");

  const [advisor, owner] = (await screen.findAllByRole("row")).slice(1).map((row) => within(row));
  // Türkiye saatiyle: UTC 21.15 ertesi gündür.
  expect(advisor!.getByText("29 Aralık 2026 00:15")).toBeInTheDocument();
  expect(advisor!.getByText("Mehmet Kaya, mali müşavir")).toBeInTheDocument();
  expect(advisor!.getByText("mehmet@ornek.test")).toBeInTheDocument();
  expect(advisor!.getByRole("link", { name: "Ayşe Yılmaz" })).toHaveAttribute("href", "/app/f/12/personel/5");
  expect(advisor!.getByText("Sağlık raporu")).toBeInTheDocument();
  expect(advisor!.getByText("20 Aralık 2026 tarihinde yüklendi")).toBeInTheDocument();
  expect(owner!.getByText("Kendisi")).toBeInTheDocument();
  expect(owner!.getByText("20 Aralık 2026 tarihinde çalışan gönderdi")).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Belge erişim kaydı" })).toHaveAttribute("href", "/app/f/12/belge-erisimleri");
});

test("kayıt sayfalanır", async () => {
  serverWith({
    [LIST]: pageOf([byAdvisor], 26),
    "GET /firmalar/12/belge-erisimleri?page=2": pageOf([{ ...byAdvisor, id: 1, name: "Fatma Demir" }], 26, 2),
  });
  const { user } = renderApp("/app/f/12/belge-erisimleri");

  expect(await screen.findByText("26 açılış, sayfa 1 / 2")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Sonraki" }));

  expect(await screen.findByText("Fatma Demir, mali müşavir")).toBeInTheDocument();
});

test("personelin sayfasından gelince yalnız onun belgeleri görünür, hepsine dönülebilir", async () => {
  const server = serverWith({
    "GET /firmalar/12/personel/5/belgeler": { body: [] },
    [`${LIST}&employeeId=5`]: pageOf([]),
    [LIST]: pageOf([byAdvisor]),
  });
  const { user } = renderApp("/app/f/12/personel/5");

  await user.click(await screen.findByRole("link", { name: "Kimler açtı" }));

  expect(await screen.findByText(/Yalnız Ayşe Yılmaz adlı personelin/)).toBeInTheDocument();
  expect(await screen.findByText("Henüz açılan belge yok.")).toBeInTheDocument();
  expect(server.sent(LIST)).toHaveLength(0);
  await user.click(screen.getByRole("link", { name: "Bütün personeli göster" }));

  expect(await screen.findByText("Mehmet Kaya, mali müşavir")).toBeInTheDocument();
});

test("müşavir kaydın bağlantısını görmez, adresini yazsa da kayıt istenmez", async () => {
  const server = serverWith({ "GET /firmalar/12/personel/5/belgeler": { body: [] } }, "Advisor");
  const { router } = renderApp("/app/f/12/personel/5");

  await screen.findByRole("button", { name: "Belge yükle" });
  expect(screen.queryByRole("link", { name: "Kimler açtı" })).toBeNull();
  expect(screen.queryByRole("link", { name: "Belge erişim kaydı" })).toBeNull();

  await router.navigate("/app/f/12/belge-erisimleri");
  await waitFor(() => expect(screen.getByText("Bu kaydı yalnız firmanın yetkilisi görür.")).toBeInTheDocument());
  expect(server.sent(LIST)).toHaveLength(0);
});
