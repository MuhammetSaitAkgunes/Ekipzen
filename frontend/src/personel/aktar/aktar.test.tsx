import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import type { ImportColumns, ImportRow } from "../../api/employeeImport";
import { startSession } from "../../api/session";
import { renderApp } from "../../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../../test/server";
import { assign, importFields, missingFields } from "./mapping";

const root = "/firmalar/12/personel/aktarim";
const columns: ImportColumns = {
  sheets: ["Ocak", "Şubat"],
  sheet: "Ocak",
  headerRow: 3,
  columns: [
    { index: 0, header: "ADI SOYADI", example: "Ayşe Yılmaz", field: "FullName" },
    { index: 1, header: "Resmî No", example: "…10", field: null },
    { index: 3, header: "SGK Giriş", example: "05.01.2026", field: "HireDate" },
  ],
};

const row = (no: number, extra: Partial<ImportRow>): ImportRow => ({
  row: no, isHidden: false, status: "New", firstName: "Ayşe", lastName: `Kişi${no}`, birthDate: null, hireDate: "2026-01-05",
  jobTitle: null, hasNationalId: true, employeeId: null, note: null, issues: [], occupation: null, written: [], differences: [], wage: null, notices: [], ...extra,
});
const rows = [
  row(4, {}),
  row(5, { status: "Invalid", issues: [{ field: "NationalId", message: "TC kimlik numarası geçersiz." }] }),
  row(6, { status: "Existing", employeeId: 40, note: "Bu TC kimlik numarasıyla kayıtlı: Eski Kişi." }),
];
const savedRows = [row(4, { status: "Added", employeeId: 41 }), ...rows.slice(1)];

const serverWith = (handlers: Parameters<typeof fakeServer>[0] = {}) =>
  fakeServer({
    "GET /firmalar": { body: [] },
    "GET /firmalar/12/personel/kodlar": { body: { terminationReasons: [], incentives: [{ code: "05510", name: "Beş puan indirimi" }] } },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "CompanyAdmin" } },
    [`POST ${root}/sutunlar`]: { body: columns },
    [`POST ${root}/onizleme`]: { body: { rows } },
    [`POST ${root}`]: { body: { rows: savedRows } },
    ...handlers,
  });

const formOf = (call: { body: unknown } | undefined) =>
  Object.fromEntries([...(call!.body as FormData).entries()].filter(([name]) => name !== "file"));

const openFile = async (name = "liste.xlsx", content = "icerik") => {
  const view = renderApp("/app/f/12/personel/aktar");
  await view.user.upload(await screen.findByLabelText("Excel dosyası"), new File([content], name));
  return view;
};

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("dosya eşlenir, önizlenir, kaydedilir; atlananlar nedeniyle görünür", async () => {
  const server = serverWith();
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));

  expect(await screen.findByLabelText("ADI SOYADI karşılığı")).toHaveValue("FullName");
  await user.selectOptions(screen.getByLabelText("Resmî No karşılığı"), "TC kimlik no");
  await user.click(screen.getByRole("button", { name: "Önizle" }));

  expect(await screen.findByText("3 satır okundu: 1 kişi eklenecek. Henüz hiçbir şey kaydedilmedi.")).toBeInTheDocument();
  expect(within(screen.getByRole("region", { name: "Hatalı (1)" })).getByRole("row", { name: "5 Ayşe Kişi5 TC kimlik no: TC kimlik numarası geçersiz." })).toBeInTheDocument();
  expect(within(screen.getByRole("region", { name: "Zaten kayıtlı (1)" })).getByRole("link", { name: "Kartı aç" })).toHaveAttribute("href", "/app/f/12/personel/40");
  expect(server.sent(`POST ${root}`)).toHaveLength(0);

  await user.click(screen.getByRole("button", { name: "1 kişiyi kaydet" }));

  expect(await screen.findByText("1 kişi eklendi. 2 satırdan bir şey yazılmadı, nedenleri aşağıda.")).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Personel listesi" })).toHaveAttribute("href", "/app/f/12/personel");
  const selection = { sheet: "Ocak", headerRow: "3", "columns[0]": "FullName", "columns[1]": "NationalId", "columns[3]": "HireDate" };
  expect(formOf(server.sent(`POST ${root}/onizleme`)[0])).toEqual(selection);
  expect(formOf(server.sent(`POST ${root}`)[0])).toEqual({ ...selection, requestId: expect.any(String) });
});

test("yanıtı gelmeyen kayıt aynı numarayla yinelenir", async () => {
  let reached = false;
  const server = serverWith({ [`POST ${root}`]: () => (reached ? { body: { rows: savedRows } } : problem(503, "Şu an ulaşılamıyor.")) });
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  await user.click(await screen.findByRole("button", { name: "Önizle" }));
  await user.click(await screen.findByRole("button", { name: "1 kişiyi kaydet" }));

  expect(await screen.findByRole("alert")).toHaveTextContent("Yeniden Kaydet'e basın; kimse ikinci kez eklenmez.");
  reached = true;
  await user.click(screen.getByRole("button", { name: "1 kişiyi kaydet" }));

  await screen.findByText(/^1 kişi eklendi\./);
  const [first, second] = server.sent(`POST ${root}`).map((call) => formOf(call)["requestId"]);
  expect(second).toBe(first);
});

test("okunamayan dosyanın nedeni görünür, büyük dosya hiç gönderilmez", async () => {
  const server = serverWith({ [`POST ${root}/sutunlar`]: problem(400, "Doğrulama hatası.", { errors: { File: ["Dosya parolalı."] } }) });
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("Dosya parolalı.");

  await user.upload(screen.getByLabelText("Excel dosyası"), new File([new Uint8Array(5 * 1024 * 1024 + 1)], "buyuk.xlsx"));

  expect(screen.getByRole("alert")).toHaveTextContent("Dosya 5 MB'tan büyük.");
  expect(screen.getByRole("button", { name: "Devam" })).toBeDisabled();
  expect(server.sent(`POST ${root}/sutunlar`)).toHaveLength(1);
});

test("sayfa ya da başlık satırı değişince sütunlar yeniden okunur; önizlemeden dönünce seçimler durur", async () => {
  const server = serverWith({
    [`POST ${root}/sutunlar`]: ({ body }) => ({ body: (body as FormData).get("sheet") === "Şubat" ? { ...columns, sheet: "Şubat", headerRow: 1 } : columns }),
  });
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  await user.selectOptions(await screen.findByLabelText("Sayfa"), "Şubat");
  await waitFor(() => expect(screen.getByLabelText("Başlıkların satırı")).toHaveValue("1"));
  await user.selectOptions(screen.getByLabelText("Başlıkların satırı"), "2");
  await waitFor(() => expect(server.sent(`POST ${root}/sutunlar`)).toHaveLength(3));
  expect(server.sent(`POST ${root}/sutunlar`).map(formOf)).toEqual([{}, { sheet: "Şubat" }, { sheet: "Şubat", headerRow: "2" }]);

  await user.selectOptions(await screen.findByLabelText("Resmî No karşılığı"), "IBAN");
  await user.click(screen.getByRole("button", { name: "Önizle" }));
  await user.click(await screen.findByRole("button", { name: "Sütunlara dön" }));

  expect(screen.getByLabelText("Resmî No karşılığı")).toHaveValue("Iban");
});

test("adında fazla boşluk olan sayfa seçili görünür ve adı değişmeden gider", async () => {
  const sheets = ["Ocak", "Personel ", "Eski  Liste"];
  const server = serverWith({
    [`POST ${root}/sutunlar`]: ({ body }) => ({ body: { ...columns, sheets, sheet: (body as FormData).get("sheet") ?? "Personel " } }),
  });
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  expect(await screen.findByLabelText("Sayfa")).toHaveValue("Personel ");

  await user.selectOptions(screen.getByLabelText("Sayfa"), "Eski  Liste");
  await waitFor(() => expect(screen.getByLabelText("Sayfa")).toHaveValue("Eski  Liste"));
  await user.click(screen.getByRole("button", { name: "Önizle" }));

  await screen.findByText(/satır okundu/);
  expect(formOf(server.sent(`POST ${root}/onizleme`)[0])["sheet"]).toBe("Eski  Liste");
});

test("Excel'de gizli satır önizlemede belli olur", async () => {
  serverWith({ [`POST ${root}/onizleme`]: { body: { rows: [row(4, {}), row(5, { isHidden: true })] } } });
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  await user.click(await screen.findByRole("button", { name: "Önizle" }));

  expect(await screen.findByText(/^1 satır Excel'de gizli ya da süzülmüş/)).toBeInTheDocument();
  expect(screen.getByRole("row", { name: /^5 Gizli Ayşe Kişi5/ })).toBeInTheDocument();
  expect(screen.getAllByText("Gizli")).toHaveLength(1);
});

const wageColumns = { ...columns, columns: [...columns.columns, { index: 4, header: "Ücret", example: "45678", field: "Wage" as const }] };

test("ücretin ayı ve toplu alanlar seçili gelmez; seçilince önizleme yenilenir, ay seçilmeden kaydedilmez", async () => {
  const wage = { effectiveFrom: "2026-11-01", amount: 45678.9, basis: "Net" as const };
  const server = serverWith({
    [`POST ${root}/sutunlar`]: { body: wageColumns },
    [`POST ${root}/onizleme`]: ({ body }) => ({ body: { rows: [row(4, { written: ["NationalId", "OccupationCode"], occupation: { code: "2411.05", name: "Mali Denetçi" }, wage: (body as FormData).get("wageFrom") ? wage : null })] } }),
  });
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  await user.click(await screen.findByRole("button", { name: "Önizle" }));

  const month = await screen.findByLabelText("Dosyadaki ücretin geçerli olduğu ilk ay");
  for (const label of ["Çalışma şekli", "Sigorta durumu", "Teşvik kanun no", "Engellilik derecesi", "Asgari ücret istisnası"]) expect(screen.getByLabelText(label)).toHaveValue("");
  expect(month).toHaveValue("");
  expect(screen.getByRole("button", { name: "1 kişiyi kaydet" })).toBeDisabled();
  expect(screen.getByText("Kaydetmek için yukarıdan ücretin geçerli olduğu ilk ayı seçin.")).toBeInTheDocument();

  await user.selectOptions(month, "2026-11-01");
  expect(await screen.findByRole("row", { name: "4 Ayşe Kişi4 5 Ocak 2026 TC kimlik no, SGK meslek kodu (2411.05 Mali Denetçi) 45.678,90 TL net Kasım 2026 ayından beri" })).toBeInTheDocument();
  await user.selectOptions(screen.getByLabelText("Teşvik kanun no"), "05510");
  await user.selectOptions(screen.getByLabelText("Engellilik derecesi"), "Yok");
  await waitFor(() => expect(server.sent(`POST ${root}/onizleme`)).toHaveLength(4));
  await user.click(await screen.findByRole("button", { name: "1 kişiyi kaydet" }));

  await screen.findByText(/^1 kişi eklendi/);
  expect(formOf(server.sent(`POST ${root}`)[0])).toMatchObject({ wageFrom: "2026-11-01", incentive: "05510", disability: "None" });
  expect(formOf(server.sent(`POST ${root}`)[0])).not.toHaveProperty("insurance");
});

test("kayıtlı kişinin dolacak, farklı olan ve yazılamayan bilgileri görünür", async () => {
  const kept = { differences: ["JobTitle" as const], notices: [{ field: "Wage" as const, message: "Ücret günlük." }] };
  const completing = row(4, { status: "Completing", employeeId: 40, written: ["NationalId", "Iban"], ...kept });
  const unsure = row(5, { status: "Existing", employeeId: null, note: "Hangisi olduğu belli değil." });
  serverWith({
    [`POST ${root}/onizleme`]: { body: { rows: [completing, unsure] } },
    [`POST ${root}`]: { body: { rows: [{ ...completing, status: "Completed" }, unsure] } },
  });
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  await user.click(await screen.findByRole("button", { name: "Önizle" }));

  expect(await screen.findByText("2 satır okundu: 0 kişi eklenecek, 1 kişinin boş bilgileri tamamlanacak. Henüz hiçbir şey kaydedilmedi.")).toBeInTheDocument();
  expect(within(screen.getByRole("region", { name: "Tamamlanacak (1)" })).getByRole("row", { name: /^4 Ayşe Kişi4 Kartı aç TC kimlik no, IBAN Kayıtlıyla uyuşmuyor, alınmaz: Görev Aylık ücret: Ücret günlük\./ })).toBeInTheDocument();
  expect(within(screen.getByRole("region", { name: "Zaten kayıtlı (1)" })).queryByRole("link")).not.toBeInTheDocument();

  await user.click(screen.getByRole("button", { name: "1 kişiyi kaydet" }));

  expect(await screen.findByText("0 kişi eklendi, 1 kişinin boş bilgileri tamamlandı. 1 satırdan bir şey yazılmadı, nedenleri aşağıda.")).toBeInTheDocument();
  expect(screen.getByRole("region", { name: "Bakmanız gerekenler (1)" })).toHaveTextContent("Aylık ücret: Ücret günlük.");
});

test("karttaki ad dosyadakinden farklıysa hangi karta yazılacağı görünür", async () => {
  const note = "Bu TC kimlik numarasıyla kayıtlı: Ayşe Kaya.";
  serverWith({
    [`POST ${root}/onizleme`]: { body: { rows: [
      row(4, { status: "Completing", employeeId: 40, note, written: ["Iban"], differences: ["LastName"] }),
      row(5, { status: "Completing", employeeId: 41, note: "Bu TC kimlik numarasıyla kayıtlı: Ayşe Kişi5.", written: ["Iban"] }),
    ] } },
  });
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  await user.click(await screen.findByRole("button", { name: "Önizle" }));

  expect(await screen.findByText(note)).toBeInTheDocument();
  expect(screen.queryByText(/kayıtlı: Ayşe Kişi5/)).not.toBeInTheDocument();
});

test("tek sütundaki adın nereden bölündüğü önizlemede düzeltilir", async () => {
  const server = serverWith({
    [`POST ${root}/onizleme`]: ({ body }) => {
      const [firstName, lastName] = (body as FormData).get("surnameWords[4]") === "2" ? ["Ayşe", "Yılmaz Kaya"] : ["Ayşe Yılmaz", "Kaya"];
      return { body: { rows: [row(4, { firstName, lastName }), row(5, {})] } };
    },
  });
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  await user.click(await screen.findByRole("button", { name: "Önizle" }));

  await user.selectOptions(await screen.findByLabelText("Ayşe Yılmaz Kaya: soyadı"), "Yılmaz Kaya");
  expect(await screen.findByLabelText("Ayşe Yılmaz Kaya: soyadı")).toHaveDisplayValue("Yılmaz Kaya");
  await waitFor(() => expect(screen.getAllByRole("cell", { name: "Ayşe" })).toHaveLength(2));
  expect(screen.queryByLabelText("Ayşe Kişi5: soyadı")).not.toBeInTheDocument();
  await user.click(await screen.findByRole("button", { name: "2 kişiyi kaydet" }));

  await screen.findByText(/kişi eklendi/);
  expect(formOf(server.sent(`POST ${root}`)[0])).toMatchObject({ "surnameWords[4]": "2" });
});

test("seçimden sonra yenilenemeyen önizleme kaydedilmez", async () => {
  let fails = true;
  serverWith({
    [`POST ${root}/onizleme`]: ({ body }) => ((body as FormData).get("workType") && fails ? problem(503, "Şu an ulaşılamıyor.") : { body: { rows } }),
  });
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  await user.click(await screen.findByRole("button", { name: "Önizle" }));
  await user.selectOptions(await screen.findByLabelText("Çalışma şekli"), "Tam zamanlı");

  expect(await screen.findByRole("alert")).toHaveTextContent("Şu an ulaşılamıyor.");
  expect(screen.getByRole("button", { name: "1 kişiyi kaydet" })).toBeDisabled();
  fails = false;
  await user.click(screen.getByRole("button", { name: "Yeniden dene" }));
  await waitFor(() => expect(screen.getByRole("button", { name: "1 kişiyi kaydet" })).toBeEnabled());
});

test("zorunlu sütun seçilmeden önizlenemez", async () => {
  serverWith();
  const { user } = await openFile();
  await user.click(screen.getByRole("button", { name: "Devam" }));
  await user.selectOptions(await screen.findByLabelText("SGK Giriş karşılığı"), "Aktarma");

  expect(screen.getByText("Devam etmek için şunların sütununu da seçin: İşe giriş tarihi.")).toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Önizle" })).toBeDisabled();
});

test("bir alan tek sütundan gelir, ad soyad birlikte ve ayrı ayrı seçilemez", () => {
  expect(assign({ 0: "Phone", 1: "Email" }, 2, "Phone")).toEqual({ 1: "Email", 2: "Phone" });
  expect(assign({ 0: "FirstName", 1: "LastName", 2: "Email" }, 3, "FullName")).toEqual({ 2: "Email", 3: "FullName" });
  expect(assign({ 0: "FullName" }, 1, "FirstName")).toEqual({ 1: "FirstName" });
  expect(assign({ 0: "Phone" }, 0, null)).toEqual({});
  expect(missingFields({ 0: "FirstName" })).toEqual(["Soyad", "İşe giriş tarihi"]);
  expect(new Set(importFields.map(({ name }) => name)).size).toBe(33);
});

test("personel listesinden açılır", async () => {
  serverWith({ "POST /firmalar/12/personel/ara": { body: { items: [], total: 0, page: 1, pageSize: 25 } } });
  const { user, address } = renderApp("/app/f/12/personel");
  await user.click(await screen.findByRole("link", { name: "Excel'den aktar" }));
  expect(address()).toBe("/app/f/12/personel/aktar");
});
