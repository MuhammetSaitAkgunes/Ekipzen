import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import type { ExpiringDocument, ExpiringDocuments } from "../api/expiry";
import { startSession } from "../api/session";
import { fakeServer, person, sessionOf } from "../test/server";
import { renderApp } from "../test/renderApp";

const ADDRESS = "/app/belge-sureleri";
const cinar = { id: 7, name: "Çınar Ltd.", available: true };
const defne = { id: 12, name: "Defne A.Ş.", available: true };

const rapor: ExpiringDocument = {
  companyId: 7, companyName: "Çınar Ltd.", documentId: 3, employeeId: 41, employeeName: "Uydurma Kişi",
  typeName: "Sağlık raporu", expiresOn: "2026-12-20", daysLeft: -5,
};
const izin: ExpiringDocument = {
  companyId: 12, companyName: "Defne A.Ş.", documentId: 3, employeeId: 41, employeeName: "Deneme Kişi",
  typeName: "Çalışma izni", expiresOn: "2027-01-05", daysLeft: 11,
};

const answer = (extra: Partial<ExpiringDocuments> = {}) => ({
  body: { warningDays: 30, companies: [cinar, defne], documents: [rapor, izin], ...extra },
});

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("bütün firmaların belgeleri tek listede, süresi geçen ayırt edilir", async () => {
  fakeServer({ "GET /firmalar/belge-sureleri": answer() });
  renderApp(ADDRESS);

  expect(await screen.findByRole("row", { name: "Uydurma Kişi Çınar Ltd. Sağlık raporu 20 Aralık 2026 5 gün geçti" })).toBeInTheDocument();
  expect(screen.getByRole("row", { name: "Deneme Kişi Defne A.Ş. Çalışma izni 5 Ocak 2027 11 gün kaldı" })).toBeInTheDocument();
  expect(document.title).toBe("Belge süreleri · Ekipzen");
});

test("satır, personelin kendi firmasındaki sayfasına götürür", async () => {
  fakeServer({ "GET /firmalar/belge-sureleri": answer() });
  const { user, address } = renderApp(ADDRESS);

  // İki firmada da aynı numaralı personel var; adres firmayı ayırmalı.
  await user.click(await screen.findByRole("link", { name: "Deneme Kişi" }));

  await waitFor(() => expect(address()).toBe("/app/f/12/personel/41"));
});

test("tek firması olan kişiye firma sütunu gösterilmez, son gün söylenir", async () => {
  fakeServer({ "GET /firmalar/belge-sureleri": answer({ companies: [cinar], documents: [{ ...rapor, daysLeft: 0 }] }) });
  renderApp(ADDRESS);

  expect(await screen.findByText("Bugün son gün")).toBeInTheDocument();
  expect(screen.queryByRole("columnheader", { name: "Firma" })).toBeNull();
});

test("okunamayan firma sessizce atlanmaz, yeniden denenebilir", async () => {
  let open = false;
  fakeServer({
    "GET /firmalar/belge-sureleri": () => answer({ companies: [{ ...cinar, available: open }, defne], documents: open ? [rapor] : [] }),
  });
  const { user } = renderApp(ADDRESS);

  expect(await screen.findByText("Okunabilen firmalarda süresi yaklaşan belge yok")).toBeInTheDocument();
  expect(screen.getByText(/listede yok: Çınar Ltd\./)).toBeInTheDocument();
  open = true;
  await user.click(screen.getByRole("button", { name: "Yeniden dene" }));

  expect(await screen.findByRole("link", { name: "Uydurma Kişi" })).toBeInTheDocument();
  expect(screen.queryByText(/listede yok/)).toBeNull();
});

test("personelin dosyasından dönünce liste yeniden okunur", async () => {
  let renewed = false;
  fakeServer({ "GET /firmalar/belge-sureleri": () => answer({ documents: renewed ? [izin] : [rapor, izin] }) });
  const { user, router } = renderApp(ADDRESS);
  await user.click(await screen.findByRole("link", { name: "Uydurma Kişi" }));

  renewed = true;
  await router.navigate(ADDRESS);

  await waitFor(() => expect(screen.queryByRole("link", { name: "Uydurma Kişi" })).toBeNull());
  expect(await screen.findByRole("link", { name: "Deneme Kişi" })).toBeInTheDocument();
});

test("belge yoksa bunu söyler", async () => {
  fakeServer({ "GET /firmalar/belge-sureleri": answer({ documents: [] }) });
  renderApp(ADDRESS);

  expect(await screen.findByRole("heading", { name: "Süresi yaklaşan belge yok" })).toBeInTheDocument();
});

test("sayfaya firma menüsünden ve Firmalarım'dan gidilir", async () => {
  fakeServer({
    "GET /firmalar": { body: [{ ...cinar, role: "Advisor" }, { ...defne, role: "CompanyAdmin" }] },
    "GET /firmalar/7": { body: { id: 7, name: "Çınar Ltd.", role: "Advisor" } },
    "GET /firmalar/belge-sureleri": answer(),
  });
  const { user, router, address } = renderApp("/app");
  await user.click(await screen.findByRole("link", { name: "Belge süreleri" }));
  expect(address()).toBe(ADDRESS);

  await router.navigate("/app/f/7");
  const menu = await screen.findByRole("navigation", { name: "Firma menüsü" });
  expect(within(menu).getByRole("link", { name: "Belge süreleri" })).toHaveAttribute("href", ADDRESS);
});
