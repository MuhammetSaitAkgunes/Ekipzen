import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import type { FileDownload, FilePerson } from "../api/payrollFiles";
import { startSession } from "../api/session";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { saveFile } from "../ui/saveFile";

vi.mock("../ui/saveFile", () => ({ saveFile: vi.fn<(content: Blob, name: string) => void>() }));

const ROOT = "/firmalar/12/dosyalar";
const PEOPLE = `${ROOT}/personel?format=genel&year=2026&month=11`;

const worker = (employeeId: number, firstName: string, extra: Partial<FilePerson> = {}): FilePerson => ({
  employeeId, firstName, lastName: "Yılmaz", hireDate: "2026-11-02", terminationDate: null, preselected: true, missing: [], notes: [], ...extra,
});
const TIMESHEET = `${ROOT}/puantaj?format=genel&year=2026&month=11`;
const open11 = { closingId: null, closedAtUtc: null, addedLater: 0, people: [] };
const old = { hireDate: "2025-01-06", preselected: false };
const download: FileDownload = {
  id: 1, downloadedAtUtc: "2026-12-01T20:30:00Z", role: "Advisor", name: "Mehmet Kaya", email: "mehmet@ornek.test", kind: "Employees",
  format: "Örnek Program", month: "2026-11-01", rowCount: 2,
};

const serverWith = (handlers: Parameters<typeof fakeServer>[0], role = "CompanyAdmin") =>
  fakeServer({
    "GET /firmalar": { body: [{ id: 12, name: "Defne A.Ş.", role, available: true }] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role } },
    [`GET ${ROOT}/bicimler`]: { body: [{ code: "genel", name: "Genel Excel" }, { code: "ornek", name: "Örnek Program" }] },
    [`GET ${ROOT}/indirmeler?page=1`]: { body: { items: [], total: 0, page: 1, pageSize: 25 } },
    [`GET ${PEOPLE}`]: { body: [worker(5, "Ayşe"), worker(6, "Burak", old)] },
    [`GET ${TIMESHEET}`]: { body: open11 },
    ...handlers,
  });

const open = () => renderApp("/app/f/12/dosyalar?ay=2026-11");
const button = (count: number) => screen.findByRole("button", { name: `Personel dosyasını indir (${count} satır)` });

beforeEach(() => {
  startSession(sessionOf(person("ayse")));
  vi.mocked(saveFile).mockClear();
});

test("o ay işe giren seçili gelir, seçilenlerin dosyası iner ve kaydı görünür", async () => {
  const logs = [{ items: [], total: 0 }, { items: [download], total: 1 }];
  const server = serverWith({
    [`GET ${ROOT}/indirmeler?page=1`]: () => ({ body: { page: 1, pageSize: 25, ...(logs.length > 1 ? logs.shift() : logs[0]) } }),
    [`POST ${ROOT}/personel`]: { body: new Blob(["dosya"], { type: "application/vnd.ms-excel" }) },
  });
  const { user } = open();

  expect(await screen.findByRole("checkbox", { name: "Ayşe Yılmaz" })).toBeChecked();
  expect(screen.getByRole("checkbox", { name: "Burak Yılmaz" })).not.toBeChecked();
  expect(await screen.findByText("Henüz indirilen dosya yok.")).toBeInTheDocument();
  await user.click(screen.getByRole("checkbox", { name: "Burak Yılmaz" }));
  await user.click(await button(2));

  await waitFor(() => expect(saveFile).toHaveBeenCalledOnce());
  expect(server.sent(`POST ${ROOT}/personel`)[0]!.body).toEqual({
    format: "genel", year: 2026, month: 11, people: [{ employeeId: 5, hireDate: "2026-11-02" }, { employeeId: 6, hireDate: "2025-01-06" }],
  });
  const row = (await screen.findByText("mehmet@ornek.test")).closest("tr");
  expect(row).toHaveTextContent("1 Aralık 2026 23:30Mehmet Kaya, mali müşavir");
  expect(row).toHaveTextContent("Personel dosyası, Kasım 2026Örnek Program, 2 satır");
});

test("eksiği olan kişi seçilemez; eksiği, notu ve kartının yolu görünür", async () => {
  serverWith({ [`GET ${PEOPLE}`]: { body: [
    worker(5, "Ayşe", { missing: ["TC kimlik no", "Cinsiyet"] }), worker(6, "Burak", { ...old, notes: ["Ayrılış nedeni girilmemiş, boş gider."] }),
  ] } });
  const { user } = open();

  const ayse = await screen.findByRole("checkbox", { name: "Ayşe Yılmaz" });
  expect(ayse).toBeDisabled();
  expect(ayse).not.toBeChecked();
  const row = within(ayse.closest("tr")!);
  expect(row.getByText(/TC kimlik no, Cinsiyet/)).toBeInTheDocument();
  expect(row.getByRole("link", { name: "Personel kartını aç" })).toHaveAttribute("href", "/app/f/12/personel/5");
  expect(screen.getByText(/Eksik bilgisi olan 1 kişi seçilemez/)).toBeInTheDocument();
  expect(screen.getByText("Ayrılış nedeni girilmemiş, boş gider.")).toBeInTheDocument();
  expect(await button(0)).toBeDisabled();

  await user.click(screen.getByRole("checkbox", { name: "Hepsi" }));
  expect(ayse).not.toBeChecked();
  expect(await button(1)).toBeEnabled();
  await user.click(screen.getByRole("checkbox", { name: "Hepsi" }));
  expect(await button(0)).toBeDisabled();
});

test("aynı ay çıkıp yeniden girenin iki dönemi ayrı seçilir", async () => {
  serverWith({ [`GET ${PEOPLE}`]: { body: [worker(5, "Ayşe", { ...old, terminationDate: "2026-11-10" }), worker(5, "Ayşe", { hireDate: "2026-11-16" })] } });
  open();

  const [first, second] = await screen.findAllByRole("checkbox", { name: "Ayşe Yılmaz" });
  expect(first).not.toBeChecked();
  expect(second).toBeChecked();
  expect(first!.closest("tr")).toHaveTextContent("6 Ocak 2025 ile 10 Kasım 2026 arası");
  expect(second!.closest("tr")).toHaveTextContent("16 Kasım 2026 tarihinden beri");
});

test("biçim ve ay değişince liste yeniden okunur", async () => {
  serverWith({
    [`GET ${ROOT}/personel?format=ornek&year=2026&month=11`]: { body: [worker(5, "Biçim")] },
    [`GET ${ROOT}/personel?format=ornek&year=2026&month=12`]: { body: [] },
    [`GET ${ROOT}/puantaj?format=ornek&year=2026&month=11`]: { body: open11 },
    [`GET ${ROOT}/puantaj?format=ornek&year=2026&month=12`]: { body: open11 },
  });
  const { user } = open();

  await user.selectOptions(await screen.findByLabelText("Dosya biçimi"), "Örnek Program");
  expect(await screen.findByRole("checkbox", { name: "Biçim Yılmaz" })).toBeChecked();
  await user.click(screen.getByRole("button", { name: "Sonraki ay: Aralık 2026" }));
  expect(await screen.findByText("Aralık 2026 içinde çalışan personel yok.")).toBeInTheDocument();
  expect(screen.getByLabelText("Dosya biçimi")).toHaveValue("ornek");
});

test("arada değişen bilgide neden görünür ve liste tazelenir", async () => {
  const answers = [[worker(5, "Ayşe")], [worker(5, "Ayşe", { missing: ["Ücret"] })]];
  serverWith({
    [`GET ${PEOPLE}`]: () => ({ body: answers.length > 1 ? answers.shift() : answers[0] }),
    [`POST ${ROOT}/personel`]: problem(409, "Listeyi yenileyip eksiklere yeniden bakın.", { code: "record_changed" }),
  });
  const { user } = open();

  await user.click(await button(1));

  expect(await screen.findByRole("alert")).toHaveTextContent("Listeyi yenileyip eksiklere yeniden bakın.");
  expect(screen.getByRole("checkbox", { name: "Ayşe Yılmaz" })).toBeDisabled();
  expect(saveFile).not.toHaveBeenCalled();
});

test("kapanmamış ayın puantaj dosyası yoktur, nedeni ve kapanışın yolu görünür", async () => {
  serverWith({});
  open();

  const section = within(await screen.findByRole("region", { name: "Puantaj dosyası" }));
  expect(await section.findByText(/Kasım 2026 kapalı değil/)).toBeInTheDocument();
  expect(section.getByRole("link", { name: "Ay kapanışını aç" })).toHaveAttribute("href", "/app/f/12/ay-kapanisi?ay=2026-11");
  expect(section.queryByRole("button")).not.toBeInTheDocument();
});

test("kapanan ayda herkes seçili gelir, dosya bakılan kapanıştan iner", async () => {
  const server = serverWith({
    [`GET ${TIMESHEET}`]: { body: { closingId: 7, closedAtUtc: "2026-12-01T09:00:00Z", addedLater: 2, people: [
      worker(5, "Ayşe", { ...old, terminationDate: "2026-11-10" }), worker(5, "Ayşe", { hireDate: "2026-11-16", notes: ["Ücret girilmemiş, boş gider."] }),
      worker(6, "Burak", { missing: ["TC kimlik no"] }),
    ].map((row) => ({ ...row, preselected: true, notes: [...row.notes, "Yemek günü yazılmamış, boş gider."] })) } },
    [`POST ${ROOT}/puantaj`]: { body: new Blob(["dosya"]) },
  });
  const { user } = open();

  const section = within(await screen.findByRole("region", { name: "Puantaj dosyası" }));
  expect(await section.findByText(/1 Aralık 2026 12:00 tarihinde kapatılan/)).toBeInTheDocument();
  expect(section.getByText(/Kapanıştan sonra eklenen 2 kişi bu dosyada yok/)).toBeInTheDocument();
  expect(section.getByText("Ücret girilmemiş, boş gider.")).toBeInTheDocument();
  expect(section.getAllByText(/Yemek günü yazılmamış/).map((note) => note.textContent)).toEqual(["Herkeste: Yemek günü yazılmamış, boş gider."]);
  expect(section.getByRole("checkbox", { name: "Burak Yılmaz" })).toBeDisabled();
  await user.click(section.getByRole("button", { name: "Puantaj dosyasını indir (2 satır)" }));

  await waitFor(() => expect(saveFile).toHaveBeenCalledOnce());
  expect(server.sent(`POST ${ROOT}/puantaj`)[0]!.body).toEqual({
    format: "genel", year: 2026, month: 11, closingId: 7,
    people: [{ employeeId: 5, hireDate: "2025-01-06" }, { employeeId: 5, hireDate: "2026-11-16" }],
  });
});

test("müşavir dosyayı indirir ama indirme kaydını görmez", async () => {
  const server = serverWith({}, "Advisor");
  open();

  expect(await button(1)).toBeEnabled();
  expect(screen.getByRole("link", { name: "Bordro dosyaları" })).toHaveAttribute("href", "/app/f/12/dosyalar");
  expect(screen.queryByRole("region", { name: "İndirme kaydı" })).not.toBeInTheDocument();
  expect(server.sent(`GET ${ROOT}/indirmeler?page=1`)).toHaveLength(0);
});
