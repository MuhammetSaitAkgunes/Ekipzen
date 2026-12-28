import { screen, waitFor } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { startSession } from "../api/session";
import type { PendingSubmission } from "../api/submissions";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { openFile } from "../ui/openFile";

vi.mock("../ui/openFile");

const LIST = "GET /firmalar/12/gelen-belgeler";
const ITEM = "/firmalar/12/personel/5/gelen-belgeler/3";
const item: PendingSubmission = {
  employeeId: 5, firstName: "Ayşe", lastName: "Yılmaz",
  submission: {
    id: 3, document: { type: "other", expiresOn: null, description: "periyodik muayene" }, fileName: "rapor.jpg", sizeBytes: 2048,
    sentAtUtc: "2026-12-28T09:00:00Z", status: "Pending", messageToEmployee: null, unreadable: false,
  },
};
const categories = [
  { code: "health", name: "Sağlık", types: [{ code: "health_report", name: "Sağlık raporu", requirement: "Always", hasExpiry: true }] },
  { code: "other", name: "Diğer", types: [{ code: "other", name: "Diğer belge", requirement: "Optional", hasExpiry: true }] },
];

const serverWith = (handlers: Parameters<typeof fakeServer>[0]) => fakeServer({
  "GET /firmalar": { body: [] },
  "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "Advisor" } },
  "GET /firmalar/12/belge-turleri": { body: categories },
  ...handlers,
});

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("bekleyen izin ve belge firmanın başlangıç sayfasında sayısıyla görünür", async () => {
  serverWith({
    [LIST]: { body: [item] },
    "GET /firmalar/12/izinler?page=1&status=Pending": { body: { items: [], total: 2, page: 1, pageSize: 25 } },
  });
  renderApp("/app/f/12");

  expect(await screen.findByRole("link", { name: "2 izin talebi" })).toHaveAttribute("href", "/app/f/12/izinler");
  expect(await screen.findByRole("link", { name: "1 gelen belge" })).toHaveAttribute("href", "/app/f/12/gelen-belgeler");
});

test("gelen belge açılır, türü düzeltilip personelin dosyasına eklenir", async () => {
  let pending = [item];
  const server = serverWith({
    [LIST]: () => ({ body: pending }),
    [`POST ${ITEM}/kabul`]: () => ((pending = []), { body: item.submission }),
  });
  const { user } = renderApp("/app/f/12/gelen-belgeler");

  await user.click(await screen.findByRole("button", { name: "Aç" }));
  expect(openFile).toHaveBeenCalledWith(expect.any(Function), "rapor.jpg");
  await user.click(screen.getByRole("button", { name: "Kabul et" }));
  await user.selectOptions(screen.getByLabelText("Belge türü"), "Sağlık raporu");
  await user.type(screen.getByLabelText("Son tarih"), "2027-12-31");
  await user.click(screen.getByRole("button", { name: "Dosyasına ekle" }));

  expect(await screen.findByText("Bekleyen belge yok.")).toBeInTheDocument();
  expect(server.sent(`POST ${ITEM}/kabul`)).toMatchObject([
    { body: { document: { type: "health_report", expiresOn: "2027-12-31", description: "periyodik muayene" } } },
  ]);
});

test("kabul edilmeyen belge çalışana yazılan nedenle döner", async () => {
  let pending = [item];
  const server = serverWith({
    [LIST]: () => ({ body: pending }),
    [`POST ${ITEM}/ret`]: () => ((pending = []), { body: item.submission }),
  });
  const { user } = renderApp("/app/f/12/gelen-belgeler");

  await user.click(await screen.findByRole("button", { name: "Kabul etme" }));
  await user.type(screen.getByLabelText("Çalışana açıklama"), "Fotoğraf okunmuyor.");
  await user.click(screen.getByRole("button", { name: "Kabul etme" }));

  expect(await screen.findByText("Bekleyen belge yok.")).toBeInTheDocument();
  expect(server.sent(`POST ${ITEM}/ret`)).toMatchObject([{ body: { message: "Fotoğraf okunmuyor." } }]);
});

test("çalışan arada geri aldıysa kişi nedenini görür, kapatınca satır düşer", async () => {
  let pending = [item];
  serverWith({
    [LIST]: () => ({ body: pending }),
    [`POST ${ITEM}/kabul`]: () => ((pending = []), problem(404, "Belge bulunamadı.")),
  });
  const { user } = renderApp("/app/f/12/gelen-belgeler");

  await user.click(await screen.findByRole("button", { name: "Kabul et" }));
  await user.click(screen.getByRole("button", { name: "Dosyasına ekle" }));
  expect(await screen.findByText("Belge bulunamadı.")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Vazgeç" }));

  await waitFor(() => expect(screen.getByText("Bekleyen belge yok.")).toBeInTheDocument());
});
