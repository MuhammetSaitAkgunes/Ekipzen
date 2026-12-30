import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import type { EmployeeLeaves, LeaveEntry, LeaveRequest, WorkPattern } from "../api/leaves";
import { startSession } from "../api/session";
import { cardSections } from "../personel/fields";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { parseDays, parseHours, summarizeWeek } from "./fields";

const EMPLOYEE = "/firmalar/12/personel/5";
const LEAVES = `${EMPLOYEE}/izinler`;
const PATTERNS = "/firmalar/12/calisma-duzeni";

const types = [
  { code: "annual", name: "Yıllık ücretli izin", pay: "Employer", isAnnual: true },
  { code: "paternity", name: "Eşin doğum yapması", pay: "Employer", isAnnual: false },
];
const request = (extra: Partial<LeaveRequest> = {}): LeaveRequest => ({
  id: 7, version: "s7", leave: { type: "annual", startDate: "2026-10-26", endDate: "2026-11-01", note: null }, status: "Pending", days: 3.5, legalLimit: null, reason: null, messageToEmployee: null, requestedByEmployee: false, unreadable: false, ...extra,
});
const entry = (extra: Partial<LeaveEntry>): LeaveEntry => ({ date: "2025-12-31", kind: "Opening", days: 10, balance: 10, serviceYear: null, leaveRequestId: null, note: null, ...extra });
const leaves = (requests: LeaveRequest[], extra: Partial<EmployeeLeaves["accounts"][0]> = {}): EmployeeLeaves => ({
  accounts: [{ start: "2025-01-06", end: null, available: 24, lacksOpening: false, entries: [entry({}), entry({ date: "2026-01-06", kind: null, days: 14, balance: 24, serviceYear: 1 })], ...extra }], requests,
});
const week: WorkPattern["days"] = [
  ...(["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"] as const).map((day) => ({ day, kind: "Work" as const, minutes: 540 })),
  { day: "Saturday", kind: "Off", minutes: 0 },
  { day: "Sunday", kind: "WeeklyRest", minutes: 0 },
];
const pattern = (effectiveFrom = "2024-01-01"): WorkPattern => ({ effectiveFrom, version: "d1", days: week });

const card = { ...Object.fromEntries(cardSections.flatMap((s) => s.fields).map((f) => [f.name, null])), firstName: "Ayşe", lastName: "Yılmaz", hireDate: "2025-01-06" };
const emptyPage = { items: [], total: 0, page: 1, pageSize: 25 };

const serverWith = (handlers: Parameters<typeof fakeServer>[0]) =>
  fakeServer({
    "GET /firmalar": { body: [{ id: 12, name: "Defne A.Ş.", role: "CompanyAdmin", available: true }] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "CompanyAdmin" } },
    "GET /firmalar/12/izin-turleri": { body: types },
    "GET /firmalar/12/belge-turleri": { body: [] },
    [`GET ${EMPLOYEE}`]: { body: { id: 5, version: "AAE=", employee: card, pastEmployments: [] } },
    [`GET ${EMPLOYEE}/belgeler`]: { body: [] },
    [`GET ${EMPLOYEE}/icra`]: { body: [] },
    [`GET ${EMPLOYEE}/calisma-duzeni`]: { body: [] },
    [`GET ${LEAVES}`]: { body: leaves([]) },
    [`GET ${PATTERNS}`]: { body: [pattern()] },
    "GET /firmalar/12/izinler?page=1&status=Pending": { body: emptyPage },
    "GET /firmalar/12/izin-bakiyeleri?page=1": { body: emptyPage },
    ...handlers,
  });

const section = async (name: string) => within(await screen.findByRole("region", { name }));

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("izin girilir, onaylanır, iptal edilir; defter ve bakiye her adımda güncel", async () => {
  let current = leaves([]);
  const usage = entry({ date: "2026-10-26", kind: "Usage", days: -3.5, balance: 20.5, leaveRequestId: 7 });
  const server = serverWith({
    [`GET ${LEAVES}`]: () => ({ body: current }),
    [`POST ${LEAVES}`]: () => {
      current = leaves([request()]);
      return { body: current.requests[0] };
    },
    [`POST ${LEAVES}/7/onay`]: () => {
      current = leaves([request({ status: "Approved", version: "s8" })], { available: 20.5, entries: [...leaves([]).accounts[0]!.entries, usage] });
      return { body: current.requests[0] };
    },
    [`POST ${LEAVES}/7/iptal`]: () => {
      current = leaves([request({ status: "Cancelled", reason: "Ertelendi" })]);
      return { body: current.requests[0] };
    },
  });
  const { user } = renderApp("/app/f/12/personel/5?bolum=izin");
  await user.click(await (await section("İzinler")).findByRole("button", { name: "İzin gir" }));

  expect(screen.getByLabelText("İzin türü")).toHaveFocus();
  expect(screen.getByLabelText("İzin türü")).toHaveDisplayValue("Yıllık ücretli izin");
  await user.type(screen.getByLabelText("İlk gün"), "2026-10-26");
  await user.type(screen.getByLabelText("Son gün"), "2026-11-01");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByText("İzin kaydedildi, onay bekliyor.")).toBeInTheDocument();
  expect(screen.getByText("Yıllık ücretli izin, 3,5 gün")).toBeInTheDocument();
  expect(server.sent(`POST ${LEAVES}`)).toMatchObject([{ body: {
    requestId: expect.stringMatching(/^[0-9a-f-]{36}$/), leave: { type: "annual", startDate: "2026-10-26", endDate: "2026-11-01", note: null },
  } }]);

  await user.click(screen.getByRole("button", { name: /^Onayla:/ }));
  const ledger = await section("Yıllık izin bakiyesi");
  expect(await ledger.findByRole("heading", { name: "Yıllık izin bakiyesi: 20,5 gün" })).toBeInTheDocument();
  expect(ledger.getByRole("row", { name: "26 Ekim 2026 Kullanılan izin -3,5 20,5 gün" })).toBeInTheDocument();
  expect(ledger.getByRole("row", { name: "6 Ocak 2026 1. hizmet yılı doldu +14 24 gün" })).toBeInTheDocument();
  expect(server.sent(`POST ${LEAVES}/7/onay`)).toMatchObject([{ body: { version: "s7", allowOverdraft: false } }]);

  await user.click(screen.getByRole("button", { name: /^İptal et:/ }));
  await user.type(screen.getByLabelText("Gerekçe"), "Ertelendi");
  await user.click(screen.getByRole("button", { name: "İptal et" }));
  expect(await screen.findByText("Gerekçe: Ertelendi")).toBeInTheDocument();
  expect(screen.getByRole("heading", { name: "Yıllık izin bakiyesi: 24 gün" })).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: /^(Onayla|Reddet|İptal et)/ })).toBeNull();
  expect(server.sent(`POST ${LEAVES}/7/iptal`)).toMatchObject([{ body: { version: "s8", reason: "Ertelendi" } }]);
});

test("bakiye yetmezse neden görünür; avans izin ancak ikinci onayla verilir", async () => {
  const server = serverWith({
    [`GET ${LEAVES}`]: { body: leaves([request()]) },
    [`POST ${LEAVES}/7/onay`]: ({ body }) => ((body as { allowOverdraft: boolean }).allowOverdraft
      ? { body: request({ status: "Approved" }) }
      : problem(409, "İzin 3,5 gün, bu tarihte kullanılabilecek bakiye 2 gün.", { code: "leave_balance_short", recordId: 7 })),
  });
  const { user } = renderApp("/app/f/12/personel/5?bolum=izin");

  await user.click(await screen.findByRole("button", { name: /^Onayla:/ }));
  expect(await screen.findByText(/kullanılabilecek bakiye 2 gün/)).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: /^Avans izin olarak onayla:/ }));

  await expect.poll(() => server.sent(`POST ${LEAVES}/7/onay`).map(({ body }) => (body as { allowOverdraft: boolean }).allowOverdraft)).toEqual([false, true]);
});

test("açılış bakiyesi girilir; okunamayan gün gönderilmez", async () => {
  const server = serverWith({
    [`GET ${LEAVES}`]: { body: leaves([], { lacksOpening: true, entries: [] }) },
    [`POST ${EMPLOYEE}/izin-hareketleri`]: { body: leaves([]) },
  });
  const { user } = renderApp("/app/f/12/personel/5?bolum=izin");
  expect(await screen.findByText(/Açılış bakiyesi girilmedi/)).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Açılış bakiyesi gir" }));

  await user.type(screen.getByLabelText("Bakiyenin ait olduğu gün"), "2025-12-31");
  await user.type(screen.getByLabelText("Kalan gün"), "7 buçuk");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Günü 12 ya da 7,5 gibi yazın.")).toBeInTheDocument();
  expect(server.sent(`POST ${EMPLOYEE}/izin-hareketleri`)).toEqual([]);

  await user.clear(screen.getByLabelText("Kalan gün"));
  await user.type(screen.getByLabelText("Kalan gün"), "7,5");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Bakiye kaydedildi.")).toBeInTheDocument();
  expect(server.sent(`POST ${EMPLOYEE}/izin-hareketleri`)).toMatchObject([{ body: { movement: { kind: "Opening", date: "2025-12-31", days: 7.5, note: null } } }]);
});

test("firmanın izinlerinde bekleyen karara bağlanır, bakiyeler kişi kişi görünür", async () => {
  let pending = [{ employeeId: 5, firstName: "Ayşe", lastName: "Yılmaz", request: request() }];
  const server = serverWith({
    "GET /firmalar/12/izinler?page=1&status=Pending": () => ({ body: { ...emptyPage, items: pending, total: pending.length } }),
    "GET /firmalar/12/izinler?page=1": { body: { ...emptyPage, items: [{ ...pending[0]!, request: request({ status: "Rejected", days: null }) }], total: 1 } },
    "GET /firmalar/12/izin-bakiyeleri?page=1": { body: { ...emptyPage, total: 1, items: [
      { employeeId: 5, firstName: "Ayşe", lastName: "Yılmaz", hireDate: "2015-01-06", available: 176, pendingDays: 3.5, lacksOpening: true },
    ] } },
    [`POST ${LEAVES}/7/ret`]: () => {
      pending = [];
      return { body: request({ status: "Rejected" }) };
    },
  });
  const { user } = renderApp("/app/f/12/izinler");

  const balances = await section("Yıllık izin bakiyeleri");
  expect(await balances.findByRole("row", { name: /Ayşe Yılmaz Açılış girilmedi 6 Ocak 2015 176 gün 3,5 gün/ })).toBeInTheDocument();
  await user.click(await screen.findByRole("button", { name: /^Reddet:/ }));
  await user.click(screen.getByRole("button", { name: "Reddet" }));
  expect(await screen.findByText("Onay bekleyen izin yok.")).toBeInTheDocument();
  expect(server.sent(`POST ${LEAVES}/7/ret`)).toMatchObject([{ body: { version: "s7", reason: null } }]);

  await user.selectOptions(screen.getByLabelText("Durum"), "Hepsi");
  expect(await screen.findByText("Reddedildi", { selector: ".ez-badge" })).toBeInTheDocument();
});

test("çalışma düzeni önerilen haftayla açılır, saatleri dakikaya çevrilip kaydedilir", async () => {
  let saved: WorkPattern[] = [];
  const server = serverWith({
    [`GET ${PATTERNS}`]: () => ({ body: saved }),
    [`PUT ${PATTERNS}/2026-01-01`]: () => {
      saved = [pattern("2026-01-01")];
      return { body: saved[0] };
    },
    [`GET /firmalar/12/resmi-tatiller?yil=${new Date().getFullYear()}`]: { body: [{ date: "2026-10-28", name: "Cumhuriyet Bayramı arifesi", isHalfDay: true }] },
  });
  const { user } = renderApp("/app/f/12/calisma-duzeni");
  expect((await screen.findByText("28 Ekim 2026: Cumhuriyet Bayramı arifesi")).closest("li")).toHaveTextContent("Öğleden sonra");
  await user.click(await screen.findByRole("button", { name: "Çalışma düzeni ekle" }));

  await user.clear(screen.getByLabelText("Geçerli olduğu ilk gün"));
  await user.type(screen.getByLabelText("Geçerli olduğu ilk gün"), "2026-01-01");
  const friday = screen.getByLabelText("Cuma çalışma süresi (saat)");
  await user.clear(friday);
  await user.type(friday, "yedi");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Süreyi 9 ya da 7:30 gibi yazın.")).toBeInTheDocument();
  await user.clear(friday);
  await user.type(friday, "7:30");
  await user.selectOptions(screen.getByLabelText("Cumartesi"), "Hafta tatili");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByText("Çalışma düzeni kaydedildi.")).toBeInTheDocument();
  expect(screen.getByText(/Pazartesi - Cuma: 9:00 saat, Cumartesi: çalışılmayan gün, Pazar: hafta tatili\. Haftada 45:00 saat\./)).toBeInTheDocument();
  const body = server.sent(`PUT ${PATTERNS}/2026-01-01`)[0]!.body as { version: string | null; days: WorkPattern["days"] };
  expect(body.version).toBeNull();
  expect(body.days.map(({ kind, minutes }) => [kind, minutes])).toEqual([
    ...Array.from({ length: 4 }, () => ["Work", 540]), ["Work", 450], ["WeeklyRest", 0], ["WeeklyRest", 0],
  ]);
});

test("kişinin kendi düzeni onun sayfasından silinir, önce sorulur", async () => {
  let own = [pattern()];
  const server = serverWith({
    [`GET ${EMPLOYEE}/calisma-duzeni`]: () => ({ body: own }),
    [`DELETE ${EMPLOYEE}/calisma-duzeni/2024-01-01`]: () => {
      own = [];
      return { status: 204 };
    },
  });
  const { user } = renderApp("/app/f/12/personel/5?bolum=calisma-duzeni");
  await user.click(await screen.findByRole("button", { name: "Sil: 1 Ocak 2024" }));
  expect(server.sent(`DELETE ${EMPLOYEE}/calisma-duzeni/2024-01-01`)).toEqual([]);
  await user.click(screen.getByRole("button", { name: "Evet, sil" }));

  expect(await screen.findByText("Çalışma düzeni silindi.")).toBeInTheDocument();
  expect(screen.getByText(/Firmanın çalışma düzeniyle çalışıyor/)).toBeInTheDocument();
});

test("kanundaki süreyi aşan izin uyarılır, düzeni olmayan bekleyen iznin günü sayılmaz", async () => {
  serverWith({ [`GET ${LEAVES}`]: { body: leaves([
    request({ id: 8, leave: { type: "paternity", startDate: "2026-06-05", endDate: "2026-06-16", note: null }, days: 12, legalLimit: 10 }),
    request({ days: null }),
    request({ id: 9, unreadable: true, leave: { type: null, startDate: "2026-02-02", endDate: "2026-02-02", note: null }, days: null }),
  ]) } });
  renderApp("/app/f/12/personel/5?bolum=izin");

  const [paternity, uncounted, unreadable] = await within(await screen.findByRole("list", { name: "İzin talepleri" })).findAllByRole("listitem");
  expect(paternity).toHaveTextContent(/Kanundaki süre 10 gün, bu izin 12 gün/);
  expect(uncounted).toHaveTextContent(/Gün sayılamıyor/);
  expect(unreadable).toHaveTextContent(/2 Şubat 2026.*Türü okunamıyor/);
  expect(within(unreadable!).queryByRole("button")).toBeNull();
});

test("gün ve saat kutuları yalnız anlaşılan yazımı kabul eder", () => {
  expect(["9", "7:30", "7,5", "0:45"].map(parseHours)).toEqual([540, 450, 450, 45]);
  expect(["", "9:60", "7,25", "dokuz", "-1"].map(parseHours)).toEqual([null, null, null, null, null]);
  expect(["12", "7,5", "-2", "7.5"].map(parseDays)).toEqual([12, 7.5, -2, 7.5]);
  expect(["", "1,25", "2 gün"].map(parseDays)).toEqual([null, null, null]);
  expect(summarizeWeek(week)).toEqual(["Pazartesi - Cuma: 9:00 saat", "Cumartesi: çalışılmayan gün", "Pazar: hafta tatili"]);
});

test("çalışanın istediği izin işaretlidir; ona yazılan açıklama firmanın gerekçesinden ayrı gider", async () => {
  const pending = request({ requestedByEmployee: true });
  const server = serverWith({
    [`GET ${LEAVES}`]: { body: leaves([pending]) },
    [`POST ${LEAVES}/7/ret`]: { body: pending },
  });
  const { user } = renderApp("/app/f/12/personel/5?bolum=izin");

  expect(await screen.findByText("Çalışan istedi")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: /^Reddet/ }));
  await user.type(screen.getByLabelText("Çalışana açıklama"), "O hafta sayım var.");
  await user.type(screen.getByLabelText("Gerekçe"), "Yerine bakacak kimse yok");
  await user.click(screen.getByRole("button", { name: "Reddet" }));

  await waitFor(() => expect(server.sent(`POST ${LEAVES}/7/ret`)).toMatchObject([
    { body: { reason: "Yerine bakacak kimse yok", messageToEmployee: "O hafta sayım var." } },
  ]));
});
