import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import type { DocumentCategory, EmployeeDocument } from "../api/documents";
import { startSession } from "../api/session";
import { cardSections } from "../personel/fields";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { openFile } from "../ui/openFile";
import { saveFile } from "../ui/saveFile";
import { arrange } from "./arrange";

vi.mock("../ui/openFile");
vi.mock("../ui/saveFile");

const ROOT = "/firmalar/12/personel/5/belgeler";
const LIST = `GET ${ROOT}`;
const UPLOAD = `POST ${ROOT}`;

const categories: DocumentCategory[] = [
  { code: "identity", name: "Kimlik ve işe başvuru", types: [{ code: "identity_card", name: "Kimlik fotokopisi", requirement: "Always", hasExpiry: false }] },
  { code: "health", name: "Sağlık", types: [{ code: "health_report", name: "Sağlık raporu", requirement: "Always", hasExpiry: true }] },
];

const report: EmployeeDocument = {
  id: 9, version: "AAE=", document: { type: "health_report", expiresOn: "2099-12-31", description: "İşe giriş" },
  fileName: "rapor.pdf", sizeBytes: 1_572_864, uploadedAtUtc: "2026-12-24T22:30:00Z", withdrawal: null,
};
const card: EmployeeDocument = {
  ...report, id: 10, document: { type: "identity_card", expiresOn: null, description: null }, fileName: "kimlik.jpg", sizeBytes: 2048,
};
const withdrawn: EmployeeDocument = {
  ...report, id: 11, fileName: "baskasi.pdf", withdrawal: { atUtc: "2026-12-25T08:00:00Z", reason: "Yanlış kişinin raporu" },
};

/** Personel sayfasını açar; `handlers` belge uçlarını yazar. */
const openFolder = async (handlers: Parameters<typeof fakeServer>[0]) => {
  const empty = Object.fromEntries(cardSections.flatMap((s) => s.fields).map((f) => [f.name, null]));
  const server = fakeServer({
    "GET /firmalar": { body: [] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "Advisor" } },
    "GET /firmalar/12/personel/5": { body: { id: 5, version: "AAE=", employee: { ...empty, firstName: "Ayşe", lastName: "Yılmaz" }, pastEmployments: [] } },
    "GET /firmalar/12/belge-turleri": { body: categories },
    [LIST]: { body: [] },
    ...handlers,
  });
  const app = renderApp("/app/f/12/personel/5");
  const section = within(await screen.findByRole("region", { name: "Belgeler" }));
  await waitFor(() => expect(section.queryByText("Yükleniyor…")).toBeNull());
  return { ...app, ...server, section };
};

type Page = Awaited<ReturnType<typeof openFolder>>;

const pdf = (name = "rapor.pdf") => new File(["%PDF-"], name, { type: "application/pdf" });

const fillUpload = async ({ user, section }: Page, file = pdf()) => {
  await user.click(screen.getByRole("button", { name: "Belge yükle" }));
  await user.upload(section.getByLabelText("Dosya"), file);
  await user.selectOptions(section.getByLabelText("Belge türü"), "Sağlık raporu");
  await user.type(section.getByLabelText("Son tarih"), "2099-12-31");
};

const uploadsIn = ({ sent }: Page) => sent(UPLOAD).map((call) => Object.fromEntries(call.body as FormData));

const actionsOf = ({ section }: Page, name: string) => within(section.getByRole("group", { name }));

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("belge yüklenir, son tarihiyle görünür; sıradaki yükleme yeni numara alır", async () => {
  const stored: EmployeeDocument[] = [];
  const page = await openFolder({
    [LIST]: () => ({ body: stored }),
    [UPLOAD]: () => ({ body: (stored.push(report), report) }),
  });
  expect(page.section.getByText("Bu personelin dosyasında henüz belge yok.")).toBeInTheDocument();

  await fillUpload(page);
  await page.user.type(page.section.getByLabelText("Açıklama"), "İşe giriş");
  await page.user.click(page.section.getByRole("button", { name: "Yükle" }));

  const health = within((await page.section.findByRole("heading", { name: "Sağlık raporu" })).closest("li")!);
  expect(health.getByText("Son tarih: 31 Aralık 2099")).toBeInTheDocument();
  expect(health.getByText("rapor.pdf · 1,5 MB · 25 Aralık 2026 tarihinde yüklendi")).toBeInTheDocument();
  expect(page.section.getByRole("status")).toHaveTextContent("Belge yüklendi");
  expect(page.section.getByLabelText("Belge türü")).toHaveValue("");

  await page.user.upload(page.section.getByLabelText("Dosya"), pdf("kimlik.pdf"));
  await page.user.selectOptions(page.section.getByLabelText("Belge türü"), "Kimlik fotokopisi");
  await page.user.click(page.section.getByRole("button", { name: "Yükle" }));
  await waitFor(() => expect(uploadsIn(page)).toHaveLength(2));

  const [first, second] = uploadsIn(page);
  expect(first).toMatchObject({ type: "health_report", expiresOn: "2099-12-31", description: "İşe giriş", file: { name: "rapor.pdf" } });
  expect(second).toMatchObject({ type: "identity_card", expiresOn: "", description: "", file: { name: "kimlik.pdf" } });
  expect(second?.requestId).not.toBe(first?.requestId);
});

test("yanıtı gelmeyen yükleme aynı numarayla yinelenir", async () => {
  let online = false;
  const page = await openFolder({
    [UPLOAD]: () => {
      if (!online) throw new TypeError("Failed to fetch");
      return { body: report };
    },
  });
  await fillUpload(page);

  await page.user.click(page.section.getByRole("button", { name: "Yükle" }));
  expect(await page.section.findByRole("alert")).toHaveTextContent("ikinci bir belge oluşmaz");
  online = true;
  await page.user.click(page.section.getByRole("button", { name: "Yükle" }));

  expect(await page.section.findByRole("status")).toHaveTextContent("Belge yüklendi");
  const [first, second] = uploadsIn(page);
  expect(second).toEqual(first);
});

test("yükleme sürerken başka form açılamaz; hatası görünür, yazılanlar durur", async () => {
  let fail = () => {};
  const page = await openFolder({
    [LIST]: { body: [report] },
    [UPLOAD]: () => new Promise((resolve) => { fail = () => resolve(problem(400, "Doğrulama hatası.", { errors: { File: ["İçerik uyuşmuyor."] } })); }),
  });
  await fillUpload(page);

  await page.user.click(page.section.getByRole("button", { name: "Yükle" }));
  await page.section.findByRole("button", { name: "Yükleniyor…" });
  const row = actionsOf(page, "Sağlık raporu: rapor.pdf");
  expect(row.getByRole("button", { name: "Düzelt" })).toBeDisabled();
  expect(row.getByRole("button", { name: "Geri çek" })).toBeDisabled();
  expect(row.getByRole("button", { name: "Aç" })).toBeEnabled();
  fail();

  expect(await page.section.findByRole("alert")).toHaveTextContent("İçerik uyuşmuyor.");
  expect(page.section.getByLabelText("Belge türü")).toHaveValue("health_report");
  expect(row.getByRole("button", { name: "Düzelt" })).toBeEnabled();
});

test("düzeltme sürerken yükleme formu ve öteki satırların formu açılamaz", async () => {
  const page = await openFolder({ [LIST]: { body: [report, card] }, [`PUT ${ROOT}/9`]: () => new Promise(() => {}) });

  await page.user.click(actionsOf(page, "Sağlık raporu: rapor.pdf").getByRole("button", { name: "Düzelt" }));
  await page.user.click(page.section.getByRole("button", { name: "Kaydet" }));
  await page.section.findByRole("button", { name: "Kaydediliyor…" });

  expect(screen.queryByRole("button", { name: "Belge yükle" })).toBeNull();
  expect(actionsOf(page, "Kimlik fotokopisi: kimlik.jpg").getByRole("button", { name: "Düzelt" })).toBeDisabled();
});

test("okunamayan belge kaybolmaz: işaretlidir, açılmaz, geri çekilebilir", async () => {
  const broken = { ...report, id: 13, fileName: "", document: { ...report.document, description: null }, unreadable: true };
  const page = await openFolder({ [LIST]: { body: [broken, card] } });

  expect(page.section.getByText("Okunamıyor")).toBeInTheDocument();
  expect(page.section.getByText("1,5 MB · 25 Aralık 2026 tarihinde yüklendi")).toBeInTheDocument();
  expect(actionsOf(page, "Sağlık raporu: okunamıyor").getAllByRole("button").map((b) => b.textContent)).toEqual(["Geri çek"]);
  expect(actionsOf(page, "Kimlik fotokopisi: kimlik.jpg").getAllByRole("button")).toHaveLength(4);
});

test("çok büyük dosya gönderilmeden söylenir", async () => {
  const page = await openFolder({});
  const large = pdf();
  Object.defineProperty(large, "size", { value: 10 * 1024 * 1024 + 1 });
  await fillUpload(page, large);

  await page.user.click(page.section.getByRole("button", { name: "Yükle" }));

  expect(await page.section.findByRole("alert")).toHaveTextContent("Dosya en fazla 10 MB olabilir.");
  expect(page.section.getByLabelText("Dosya")).toBeInvalid();
  expect(page.sent(UPLOAD)).toHaveLength(0);
});

test("dosya seçilmeden gönderilmez", async () => {
  const page = await openFolder({});
  await page.user.click(screen.getByRole("button", { name: "Belge yükle" }));
  await page.user.selectOptions(page.section.getByLabelText("Belge türü"), "Kimlik fotokopisi");

  await page.user.click(page.section.getByRole("button", { name: "Yükle" }));

  expect(await page.section.findByRole("alert")).toHaveTextContent("Dosyayı seçin.");
  expect(page.sent(UPLOAD)).toHaveLength(0);
});

test("sunucunun dosya hatası kutunun altında görünür", async () => {
  const page = await openFolder({ [UPLOAD]: problem(400, "Doğrulama hatası.", { errors: { File: ["İçerik uyuşmuyor."] } }) });
  await fillUpload(page);

  await page.user.click(page.section.getByRole("button", { name: "Yükle" }));

  await waitFor(() => expect(page.section.getByLabelText("Dosya")).toHaveAccessibleDescription(/İçerik uyuşmuyor/));
  expect(page.section.getAllByRole("alert")).toHaveLength(1);
});

test("son tarih yalnız süresi olan türde sorulur, tür değişince gizlice gitmez", async () => {
  const page = await openFolder({ [UPLOAD]: { body: card } });
  await fillUpload(page);

  await page.user.selectOptions(page.section.getByLabelText("Belge türü"), "Kimlik fotokopisi");
  expect(page.section.queryByLabelText("Son tarih")).toBeNull();
  await page.user.click(page.section.getByRole("button", { name: "Yükle" }));

  await waitFor(() => expect(uploadsIn(page)).toMatchObject([{ expiresOn: "" }]));
});

test("süresi dolan önce, ötekiler katalog sırasıyla; geri çekilenler ayrı ve açılamaz görünür", async () => {
  const expired = { ...report, id: 12, document: { ...report.document, expiresOn: "2020-01-01" } };
  const { section, user } = await openFolder({ [LIST]: { body: [expired, withdrawn, card] } });

  expect((await section.findAllByRole("heading", { level: 3 })).map((h) => h.textContent)).toEqual(["Sağlık raporu", "Kimlik fotokopisi"]);
  expect(section.getByText("Dolmuş")).toBeInTheDocument();
  expect(section.getByText("Süresi doldu: 1 Ocak 2020")).toBeInTheDocument();
  await user.click(section.getByRole("button", { name: "Geri çekilenler (1)" }));
  expect(section.getByText("25 Aralık 2026 tarihinde geri çekildi: Yanlış kişinin raporu")).toBeInTheDocument();
  expect(section.getAllByRole("button", { name: "Aç" })).toHaveLength(2);
});

test("belge açılır ve adıyla iner, inmezse nedeni görünür", async () => {
  const content = new Blob(["%PDF-"], { type: "application/pdf" });
  const page = await openFolder({
    [LIST]: { body: [report, card] },
    [`GET ${ROOT}/9/dosya`]: { body: content },
    [`GET ${ROOT}/10/dosya`]: problem(404, "Belgenin dosyası sunucuda bulunamadı."),
  });
  vi.mocked(openFile).mockImplementation(async (load) => void (await load()));

  await page.user.click(actionsOf(page, "Sağlık raporu: rapor.pdf").getByRole("button", { name: "İndir" }));
  await waitFor(() => expect(saveFile).toHaveBeenCalledWith(expect.objectContaining({ type: "application/pdf" }), "rapor.pdf"));

  await page.user.click(actionsOf(page, "Sağlık raporu: rapor.pdf").getByRole("button", { name: "Aç" }));
  await waitFor(() => expect(page.sent(`GET ${ROOT}/9/dosya`)).toHaveLength(2));

  await page.user.click(actionsOf(page, "Kimlik fotokopisi: kimlik.jpg").getByRole("button", { name: "Aç" }));
  expect(await page.section.findByRole("alert")).toHaveTextContent("sunucuda bulunamadı");
});

test("düzeltme okunan sürümle gider; arada değiştiyse söylenir ve liste yenilenir", async () => {
  let current = report;
  const page = await openFolder({
    [LIST]: () => ({ body: [current] }),
    [`PUT ${ROOT}/9`]: () => {
      current = { ...report, version: "AAI=", document: { ...report.document, description: "Başkasının düzeltmesi" } };
      return problem(409, "Bu belge değiştirildi.", { code: "record_changed" });
    },
  });

  await page.user.click(page.section.getByRole("button", { name: "Düzelt" }));
  await page.user.clear(page.section.getByLabelText("Son tarih"));
  await page.user.click(page.section.getByRole("button", { name: "Kaydet" }));

  expect(await page.section.findByRole("alert")).toHaveTextContent("Bu belge değiştirildi.");
  expect(await page.section.findByText("Başkasının düzeltmesi")).toBeInTheDocument();
  expect(page.sent(`PUT ${ROOT}/9`)[0]?.body).toEqual({
    version: "AAE=", document: { type: "health_report", expiresOn: null, description: "İşe giriş" },
  });
});

test("geri çekme neden ister, belge listeden geri çekilenlere geçer", async () => {
  let current = report;
  const page = await openFolder({
    [LIST]: () => ({ body: [current] }),
    [`POST ${ROOT}/9/geri-cek`]: ({ body }) => {
      current = { ...report, withdrawal: { atUtc: "2026-12-25T08:00:00Z", reason: (body as { reason: string }).reason } };
      return { body: current };
    },
  });

  await page.user.click(page.section.getByRole("button", { name: "Geri çek" }));
  const form = within(page.section.getByRole("form", { name: "rapor.pdf: geri çek" }));
  await page.user.click(form.getByRole("button", { name: "Geri çek" }));
  expect(page.sent(`POST ${ROOT}/9/geri-cek`)).toHaveLength(0);
  await page.user.type(form.getByLabelText("Neden"), "Yanlış dosya");
  await page.user.click(form.getByRole("button", { name: "Geri çek" }));

  await page.user.click(await page.section.findByRole("button", { name: "Geri çekilenler (1)" }));
  expect(page.section.getByText(/geri çekildi: Yanlış dosya/)).toBeInTheDocument();
  expect(page.section.getByText("Bu personelin dosyasında henüz belge yok.")).toBeInTheDocument();
});

test("eksik zorunlu belge boş çerçevede durur; oradan açılan formda türü seçilidir, tamamlananlar sayılır", async () => {
  const page = await openFolder({ [LIST]: { body: [card] } });

  expect(screen.getByText("1/2")).toBeInTheDocument();
  expect(page.section.queryByRole("button", { name: "Yükle: Kimlik fotokopisi" })).toBeNull();
  await page.user.click(page.section.getByRole("button", { name: "Yükle: Sağlık raporu" }));

  expect(page.section.getByLabelText("Belge türü")).toHaveValue("health_report");
  expect(page.section.getByLabelText("Dosya")).toHaveFocus();
});

const catalog: DocumentCategory[] = [{
  code: "all", name: "Hepsi", types: [
    { code: "health_report", name: "Sağlık raporu", requirement: "Always", hasExpiry: true },
    { code: "other", name: "Diğer belge", requirement: "Optional", hasExpiry: true },
    { code: "release", name: "İbraname", requirement: "AfterTermination", hasExpiry: false },
  ],
}];
const dated = (id: number, expiresOn: string | null, type = "health_report"): EmployeeDocument => ({ ...report, id, document: { type, expiresOn, description: null } });
const statesOf = (documents: EmployeeDocument[], hasLeft = false) => {
  const { missing, filed, required, complete } = arrange(catalog, documents, hasLeft, "2026-12-30");
  return { missing: missing.map(({ code }) => code), filed: filed.map(({ document, state }) => [document.id, state]), done: `${complete}/${required}` };
};

test("süre uyarısı yalnız geçerli belge içindir: yenisi olan, tarihsiz yenilenen ve ayrılanınki uyarmaz", () => {
  expect(statesOf([dated(1, "2026-12-29")])).toEqual({ missing: [], filed: [[1, "expired"]], done: "0/1" });
  expect(statesOf([dated(1, "2026-12-30")])).toEqual({ missing: [], filed: [[1, "soon"]], done: "1/1" });
  expect(statesOf([dated(1, "2027-01-30")])).toEqual({ missing: [], filed: [[1, "fine"]], done: "1/1" });
  expect(statesOf([dated(1, "2020-01-01"), dated(2, "2027-01-14")])).toEqual({ missing: [], filed: [[2, "soon"], [1, "fine"]], done: "1/1" });
  expect(statesOf([dated(1, "2020-01-01"), dated(2, null)]).done).toBe("1/1");
  expect(statesOf([dated(1, null), dated(2, "2020-01-01")]).done).toBe("0/1");
  expect(statesOf([dated(1, "2020-01-01", "other"), dated(2, "2021-01-01", "other")])).toEqual({ missing: ["health_report"], filed: [[1, "expired"], [2, "expired"]], done: "0/1" });
  expect(statesOf([dated(1, "2020-01-01")], true)).toEqual({ missing: ["release"], filed: [[1, "fine"]], done: "1/2" });
});
