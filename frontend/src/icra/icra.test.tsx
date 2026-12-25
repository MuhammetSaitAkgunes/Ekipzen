import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import type { Garnishment, GarnishmentCard } from "../api/garnishments";
import { startSession } from "../api/session";
import { cardSections } from "../personel/fields";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { formatMoney, parseMoney } from "../ui/money";
import { formatRate } from "./fields";

const ROOT = "/firmalar/12/personel/5/icra";

const card = (extra: Partial<GarnishmentCard> = {}): GarnishmentCard => ({
  office: "Deneme 3. İcra Dairesi", fileNumber: "2026/90001", creditor: null, servedOn: "2026-10-05", deductionType: "Enforcement",
  debtAmount: 48250.75, rate: "1/4", monthlyAmount: null, status: "Open", closedOn: null, ...extra,
});
const file = (id: number, extra: Partial<GarnishmentCard> = {}): Garnishment => ({ id, version: `s${id}`, garnishment: card({ fileNumber: `2026/${id}`, ...extra }) });

const employee = { ...Object.fromEntries(cardSections.flatMap((s) => s.fields).map((f) => [f.name, null])), firstName: "Ayşe", lastName: "Yılmaz", hireDate: "2026-01-05" };

const serverWith = (handlers: Parameters<typeof fakeServer>[0]) =>
  fakeServer({
    "GET /firmalar": { body: [{ id: 12, name: "Defne A.Ş.", role: "Advisor", available: true }] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "Advisor" } },
    "GET /firmalar/12/personel/5": { body: { id: 5, version: "AAE=", employee } },
    ...handlers,
  });

const openPage = () => {
  const view = renderApp("/app/f/12/personel/5");
  return { ...view, section: async (name = "İcra dosyaları") => within(await screen.findByRole("region", { name })) };
};

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("dosyalar sırası, durumu ve tutarlarıyla görünür; kapanan sıra almaz", async () => {
  serverWith({ [`GET ${ROOT}`]: { body: [
    file(1, { deductionType: "Alimony", debtAmount: null, monthlyAmount: 6000 }),
    file(2, { status: "Suspended" }),
    file(3, { status: "Closed", closedOn: "2026-12-01" }),
  ] } });
  const { section } = openPage();

  const [first, second, third] = await (await section()).findAllByRole("listitem");
  expect(first).toHaveTextContent(/2026\/1.*1\. sıra.*Açık.*5 Ekim 2026.*Nafaka.*Borç tutarıGirilmedi.*1\/4 \(%25\).*6\.000,00 TL/);
  expect(second).toHaveTextContent(/2026\/2.*2\. sıra.*Durduruldu.*İcra takibi.*48\.250,75 TL/);
  expect(third).toHaveTextContent(/2026\/3.*Kapandı: 1 Aralık 2026/);
  expect(third).not.toHaveTextContent("sıra");
  expect(within(third!).queryByRole("button", { name: /al:/ })).toBeNull();
});

test("dosya eklenir; tutar kuruşu bozulmadan, boş kutu boş gider", async () => {
  let files: Garnishment[] = [];
  const server = serverWith({
    [`GET ${ROOT}`]: () => ({ body: files }),
    [`POST ${ROOT}`]: () => {
      files = [file(1)];
      return { body: files[0] };
    },
  });
  const { user, section, address } = openPage();
  await user.click(await (await section()).findByRole("button", { name: "İcra dosyası ekle" }));

  expect(screen.getByLabelText("İcra dairesi ya da kurum")).toHaveFocus();
  expect(screen.queryByLabelText("Kapanış tarihi")).toBeNull();
  await user.type(screen.getByLabelText("İcra dairesi ya da kurum"), "Deneme 3. İcra Dairesi");
  await user.type(screen.getByLabelText("Dosya no"), "2026/1");
  await user.type(screen.getByLabelText("Tebliğ tarihi"), "2026-10-05");
  await user.selectOptions(screen.getByLabelText("Kesinti türü"), "İcra takibi");
  await user.type(screen.getByLabelText("Borç tutarı (TL)"), "1234.56");
  await user.type(screen.getByLabelText("Kesinti oranı"), "%25");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText(/kuruşu virgülle ayırın/)).toBeInTheDocument();
  expect(screen.getByLabelText("Borç tutarı (TL)")).toHaveFocus();
  expect(server.sent(`POST ${ROOT}`)).toEqual([]);

  await user.clear(screen.getByLabelText("Borç tutarı (TL)"));
  await user.type(screen.getByLabelText("Borç tutarı (TL)"), "48.250,75");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByText("İcra dosyası kaydedildi.")).toBeInTheDocument();
  expect(screen.getByRole("heading", { name: /2026\/1$/ })).toBeInTheDocument();
  expect(server.sent(`POST ${ROOT}`)).toMatchObject([{ body: {
    requestId: expect.stringMatching(/^[0-9a-f-]{36}$/),
    garnishment: { ...card({ fileNumber: "2026/1" }), debtAmount: "48250.75", rate: "%25" },
  } }]);
  expect(address()).toBe("/app/f/12/personel/5");
});

test("yanıtı gelmeyen kayıt aynı numarayla yinelenir", async () => {
  let reachable = false;
  const server = serverWith({
    [`GET ${ROOT}`]: { body: [] },
    [`POST ${ROOT}`]: () => (reachable ? { body: file(1) } : problem(500, "Server error")),
  });
  const { user, section } = openPage();
  await user.click(await (await section()).findByRole("button", { name: "İcra dosyası ekle" }));

  for (const [label, text] of [["İcra dairesi ya da kurum", "D"], ["Dosya no", "1"], ["Tebliğ tarihi", "2026-10-05"]] as const) {
    await user.type(screen.getByLabelText(label), text);
  }
  await user.selectOptions(screen.getByLabelText("Kesinti türü"), "Nafaka");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText(/ikinci bir kayıt oluşmaz/)).toBeInTheDocument();
  reachable = true;
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByText("İcra dosyası kaydedildi.");

  const ids = server.sent(`POST ${ROOT}`).map((call) => (call.body as { requestId: string }).requestId);
  expect(ids).toHaveLength(2);
  expect(new Set(ids).size).toBe(1);
});

test("dosya kapatılır: kapanış tarihi yalnız o zaman sorulur, okunan sürümle gider", async () => {
  const server = serverWith({ [`GET ${ROOT}`]: { body: [file(1)] }, [`PUT ${ROOT}/1`]: { body: file(1) } });
  const { user, section } = openPage();
  await user.click(await (await section()).findByRole("button", { name: "Düzelt: 2026/1" }));

  expect(screen.getByLabelText("Borç tutarı (TL)")).toHaveValue("48.250,75");
  await user.selectOptions(screen.getByLabelText("Durum"), "Kapandı");
  await user.type(screen.getByLabelText("Kapanış tarihi"), "2026-12-01");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByText("İcra dosyası kaydedildi.");

  expect(server.sent(`PUT ${ROOT}/1`)).toMatchObject([{ body: { version: "s1", garnishment: { status: "Closed", closedOn: "2026-12-01" } } }]);
});

test("kayıt arada değişmişse kişi güncel listeye döner", async () => {
  let current = file(1);
  serverWith({
    [`GET ${ROOT}`]: () => ({ body: [current] }),
    [`PUT ${ROOT}/1`]: () => {
      current = file(1, { debtAmount: 10 });
      return problem(409, "Bu kayıt siz düzeltirken değiştirildi.", { code: "record_changed", recordId: 1 });
    },
  });
  const { user, section } = openPage();
  await user.click(await (await section()).findByRole("button", { name: "Düzelt: 2026/1" }));
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Bu kayıt siz düzeltirken değiştirildi.")).toBeInTheDocument();

  await user.click(screen.getByRole("button", { name: "Güncel listeye dön" }));

  expect(await screen.findByText("10,00 TL")).toBeInTheDocument();
});

test("sıra değişir; başkası değiştirdiyse söylenir ve güncel sıra gösterilir", async () => {
  let files = [file(1), file(2), file(3, { status: "Closed", closedOn: "2026-12-01" })];
  let conflict = false;
  const server = serverWith({
    [`GET ${ROOT}`]: () => ({ body: files }),
    [`PUT ${ROOT}/sira`]: () => {
      files = [files[1]!, files[0]!, files[2]!];
      return conflict ? problem(409, "Sıra bu arada değişti.") : { body: files };
    },
  });
  const { user, section } = openPage();
  const order = () => screen.getAllByRole("heading", { level: 3 }).map((h) => h.textContent?.split("/")[1]);

  await user.click(await (await section()).findByRole("button", { name: "Aşağı al: 2026/1" }));
  await waitFor(() => expect(order()).toEqual(["2", "1", "3"]));
  expect(server.sent(`PUT ${ROOT}/sira`)).toMatchObject([{ body: { seen: [1, 2], wanted: [2, 1] } }]);

  conflict = true;
  await user.click(screen.getByRole("button", { name: "Yukarı al: 2026/1" }));
  expect(await screen.findByText("Sıra bu arada değişti.")).toBeInTheDocument();
  await waitFor(() => expect(order()).toEqual(["1", "2", "3"]));
});

test("okunamayan icra listesi kartı kapatmaz, yeniden denenir", async () => {
  let broken = true;
  serverWith({ [`GET ${ROOT}`]: () => (broken ? problem(400, "Olmadı.") : { body: [] }) });
  const { user, section } = openPage();

  expect(await (await section()).findByText(/İcra dosyaları okunamadı/)).toBeInTheDocument();
  expect(screen.getByRole("heading", { name: "Ayşe Yılmaz" })).toBeInTheDocument();
  broken = false;
  await user.click(screen.getByRole("button", { name: "Yeniden dene" }));

  expect(await screen.findByText("Kayıtlı icra dosyası yok.")).toBeInTheDocument();
});

test.each([
  ["48.250,75", "48250.75"], ["48250,75", "48250.75"], ["1.234", "1234"], ["6000", "6000"], [" 1 000 000,5 TL", "1000000.5"],
  ["1234.56", null], ["1,234.56", null], ["1.23,4", null], ["10,005", null], ["-5", null], ["bin", null],
])("tutar %s → %s", (text, sent) => expect(parseMoney(text)).toBe(sent));

test("tutar ve oran Türkçe yazılır", () => {
  expect(formatMoney(999_999_999.99)).toBe("999.999.999,99 TL");
  expect([formatRate("1/4"), formatRate("1/3")]).toEqual(["1/4 (%25)", "1/3 (%33,33)"]);
});
