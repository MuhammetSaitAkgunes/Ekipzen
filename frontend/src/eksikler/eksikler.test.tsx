import { focusManager } from "@tanstack/react-query";
import { act, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import type { CompanyGaps, EmployeeGaps } from "../api/documentGaps";
import { startSession } from "../api/session";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";

const ALL = "GET /eksik-belgeler";
const types = [
  { code: "identity_card", name: "Kimlik fotokopisi" },
  { code: "health_report", name: "Sağlık raporu" },
  { code: "sgk_exit", name: "SGK işten ayrılış bildirgesi" },
];
const gap = (id: number, firstName: string, extra: Partial<EmployeeGaps> = {}): EmployeeGaps => ({
  id, firstName, lastName: "Deneme", terminationDate: null, missing: ["identity_card"], expired: [], ...extra,
});
const cinar: CompanyGaps = {
  id: 7, name: "Çınar Ltd.", available: true,
  employees: [
    gap(1, "Zeynep", { expired: [{ type: "health_report", expiresOn: "2026-03-01" }] }),
    gap(2, "Ali", { terminationDate: "2026-11-30", missing: ["sgk_exit"] }),
  ],
};
const defne: CompanyGaps = { id: 12, name: "Defne A.Ş.", available: true, employees: [gap(1, "Burak")] };
const answer = (...companies: CompanyGaps[]) => ({ body: { types, companies } });

const people = () => screen.queryAllByRole("row").slice(1).map((row) => within(row).getByRole("link").textContent);

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("müşavir bütün firmaların eksiklerini tek listede görür, satırdan personelin dosyasına gider", async () => {
  fakeServer({
    "GET /firmalar": { body: [cinar, defne].map(({ id, name }) => ({ id, name, role: "Advisor", available: true })) },
    [ALL]: answer(cinar, defne),
  });
  const { user } = renderApp("/app");

  await user.click(await screen.findByRole("link", { name: "Eksik belgeler" }));

  expect(await screen.findByRole("row", { name: /^Zeynep Deneme Çınar Ltd. Eksik:\s*Kimlik fotokopisi Süresi dolmuş:\s*Sağlık raporu \(1 Mart 2026\)$/ })).toBeInTheDocument();
  expect(screen.getByRole("row", { name: /^Ali Deneme\s*Ayrıldı: 30 Kasım 2026 Çınar Ltd. Eksik:\s*SGK işten ayrılış bildirgesi$/ })).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Burak Deneme" })).toHaveAttribute("href", "/app/f/12/personel/1");
  expect(screen.getByText("3 personel, 3 eksik, 1 süresi dolmuş belge")).toBeInTheDocument();
});

test("süzgeçler listeyi daraltır, geri dönünce durur", async () => {
  fakeServer({ [ALL]: answer(cinar, defne) });
  const { user, router } = renderApp("/app/eksik-belgeler");
  await screen.findByRole("link", { name: "Burak Deneme" });

  await user.selectOptions(screen.getByLabelText("Durum"), "Süresi dolmuş");
  expect(people()).toEqual(["Zeynep Deneme"]);
  expect(screen.getByText("1 personel, 0 eksik, 1 süresi dolmuş belge")).toBeInTheDocument();

  await user.selectOptions(screen.getByLabelText("Durum"), "Hepsi");
  await user.selectOptions(screen.getByLabelText("Personel"), "Ayrılanlar");
  expect(people()).toEqual(["Ali Deneme"]);

  await user.selectOptions(screen.getByLabelText("Personel"), "Hepsi");
  await user.selectOptions(screen.getByLabelText("Belge"), "Kimlik fotokopisi");
  await user.selectOptions(screen.getByLabelText("Firma"), "Defne A.Ş.");
  expect(people()).toEqual(["Burak Deneme"]);

  await act(() => router.navigate("/app/iki-adimli-giris"));
  await act(() => router.navigate(-1));
  expect(await screen.findByLabelText("Firma")).toHaveDisplayValue("Defne A.Ş.");
  expect(people()).toEqual(["Burak Deneme"]);

  await user.selectOptions(screen.getByLabelText("Belge"), "Sağlık raporu");
  expect(screen.getByRole("heading", { name: "Seçime uyan belge yok" })).toBeInTheDocument();
});

test("adreste karşılığı olmayan süzgeç yok sayılır, eksikler gizlenmez", async () => {
  fakeServer({ [ALL]: answer(cinar, defne) });
  renderApp("/app/eksik-belgeler?firma=99&durum=x&belge=y&personel=z&sayfa=900");

  await screen.findByRole("link", { name: "Burak Deneme" });
  expect(people()).toHaveLength(3);
});

test("belge yüklenince ekrana dönen kişi satırın düştüğünü görür", async () => {
  let uploaded = false;
  fakeServer({ [ALL]: () => answer(cinar, uploaded ? { ...defne, employees: [] } : defne) });
  renderApp("/app/eksik-belgeler");
  await screen.findByRole("link", { name: "Burak Deneme" });

  // Dosya öteki sekmede yüklendi, kişi bu sekmeye döndü.
  uploaded = true;
  act(() => { focusManager.setFocused(false); focusManager.setFocused(true); });

  await waitFor(() => expect(people()).toEqual(["Zeynep Deneme", "Ali Deneme"]));
  focusManager.setFocused(undefined);
});

test("okunamayan firma listeyi düşürmez, adıyla görünür ve yeniden denenir", async () => {
  let open = false;
  fakeServer({ [ALL]: () => answer(open ? cinar : { ...cinar, available: false, employees: [] }, defne) });
  const { user } = renderApp("/app/eksik-belgeler");

  expect(await screen.findByText(/şu an okunamadı/)).toHaveTextContent("Çınar Ltd. şu an okunamadı, eksikleri bu listede yok.");
  expect(people()).toEqual(["Burak Deneme"]);
  await user.selectOptions(screen.getByLabelText("Firma"), "Çınar Ltd.");
  expect(screen.getByRole("heading", { name: "Okunan firmalarda gösterilecek belge yok" })).toBeInTheDocument();

  open = true;
  await user.click(screen.getByRole("button", { name: "Yeniden dene" }));
  await waitFor(() => expect(people()).toEqual(["Zeynep Deneme", "Ali Deneme"]));
  expect(screen.queryByText(/şu an okunamadı/)).toBeNull();
});

test("yenilenemeyen liste durur ama eski olduğunu söyler", async () => {
  let broken = false;
  fakeServer({ [ALL]: () => (broken ? problem(400, "Olmadı.") : answer(defne)) });
  renderApp("/app/eksik-belgeler");
  await screen.findByRole("link", { name: "Burak Deneme" });

  broken = true;
  act(() => { focusManager.setFocused(false); focusManager.setFocused(true); });

  expect(await screen.findByText("Liste yenilenemedi, en son okunan hali görünüyor.")).toBeInTheDocument();
  expect(people()).toEqual(["Burak Deneme"]);
  focusManager.setFocused(undefined);
});

test("uzun liste sayfalanır, süzgeç ilk sayfaya döner", async () => {
  const many = Array.from({ length: 120 }, (_, i) => gap(i + 1, `Kişi${i + 1}`, i % 2 ? {} : { missing: ["sgk_exit"] }));
  fakeServer({ [ALL]: answer({ ...defne, employees: many }) });
  const { user } = renderApp("/app/eksik-belgeler");

  expect(await screen.findByText("120 personel, 120 eksik, 0 süresi dolmuş belge, sayfa 1 / 3")).toBeInTheDocument();
  expect(people()).toHaveLength(50);
  await user.click(screen.getByRole("button", { name: "Sonraki" }));
  expect(people()[0]).toBe("Kişi51 Deneme");

  await user.selectOptions(screen.getByLabelText("Belge"), "Kimlik fotokopisi");
  expect(screen.getByText("60 personel, 60 eksik, 0 süresi dolmuş belge, sayfa 1 / 2")).toBeInTheDocument();
});

test("firma yetkilisi menüden yalnız kendi firmasının eksiklerini açar", async () => {
  const server = fakeServer({
    "GET /firmalar": { body: [{ id: 12, name: "Defne A.Ş.", role: "CompanyAdmin", available: true }] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "CompanyAdmin" } },
    "GET /firmalar/12/eksik-belgeler": { body: { types, employees: defne.employees } },
  });
  const { user, address } = renderApp("/app");

  await user.click(await screen.findByRole("link", { name: "Eksik belgeler" }));

  expect(await screen.findByRole("row", { name: /^Burak Deneme Eksik:\s*Kimlik fotokopisi$/ })).toBeInTheDocument();
  expect(address()).toBe("/app/f/12/eksik-belgeler");
  expect(screen.queryByLabelText("Firma")).toBeNull();
  expect(server.sent(ALL)).toHaveLength(0);
});

test("eksiği olmayan firmada bunu söyler", async () => {
  fakeServer({ [ALL]: answer({ ...defne, employees: [] }) });
  renderApp("/app/eksik-belgeler");

  expect(await screen.findByRole("heading", { name: "Eksik ya da süresi dolmuş belge yok" })).toBeInTheDocument();
});
