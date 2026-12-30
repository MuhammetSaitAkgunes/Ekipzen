import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import { startSession } from "../api/session";
import type { LeaveRequest } from "../api/leaves";
import type { EmployeeTimesheet, EntryDetails, TimesheetDay, TimesheetEntry } from "../api/timesheets";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { formatHours } from "./labels";
import { addMonths, lastDay } from "./month";

const MONTH = "/firmalar/12/puantaj?year=2026&month=11&onlyUnclear=false&page=1";
const PERSON = "/firmalar/12/personel/5/puantaj?year=2026&month=11";
const ENTRIES = "/firmalar/12/personel/5/puantaj-kayitlari";

/** Kasım 2026 pazar başlar; hafta sonları tatildir. */
const days = (changed: Record<number, Partial<TimesheetDay>> = {}): TimesheetDay[] =>
  Array.from({ length: 30 }, (_, index) => ({
    date: `2026-11-${String(index + 1).padStart(2, "0")}`,
    kind: index % 7 === 0 || index % 7 === 6 ? "WeeklyRest" : "Work",
    holiday: null, leave: null, reason: null, workedMinutes: 0, ...changed[index + 1],
  }));

const timesheet = (extra: Partial<EmployeeTimesheet> = {}, totals: Partial<EmployeeTimesheet["totals"]> = {}): EmployeeTimesheet => ({
  employeeId: 5, firstName: "Ayşe", lastName: "Yılmaz", days: days(), issues: [], entries: [], leaves: [], closing: null, isLeftOut: false, ...extra,
  totals: {
    premiumDays: 30, workedDays: 21, mealDays: 21, mealDaysEntered: false, weeklyRestDays: 9, offDays: 0, holidayDays: 0, annualLeaveDays: 0,
    otherPaidLeaveDays: 0, missingDays: 0, missingByReason: [], overtimeMinutes: 0, extraHoursMinutes: 0, restDayWorkDays: 0,
    restDayWorkMinutes: 0, holidayWorkDays: 0, holidayWorkMinutes: 0, ...totals,
  },
});

const entry = (id: number, details: Partial<EntryDetails>): TimesheetEntry => ({
  id, version: `s${id}`, unreadable: false,
  entry: { kind: "Absence", startDate: "2026-11-03", endDate: "2026-11-03", minutes: null, mealDays: null, reason: "absent", note: null, ...details },
});
const sick: LeaveRequest = {
  id: 8, version: "s8", leave: { type: "sick", startDate: "2026-11-05", endDate: "2026-11-09", note: null }, status: "Approved", days: 5, legalLimit: null, reason: null, messageToEmployee: null, requestedByEmployee: false, unreadable: false,
};

const month = (items: EmployeeTimesheet[], unclear = 0) => ({ body: { year: 2026, month: 11, holidays: [], unclear, people: { items, total: items.length, page: 1, pageSize: 25 }, closing: null } });

const serverWith = (handlers: Parameters<typeof fakeServer>[0]) =>
  fakeServer({
    "GET /firmalar": { body: [{ id: 12, name: "Defne A.Ş.", role: "CompanyAdmin", available: true }] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "CompanyAdmin" } },
    "GET /firmalar/12/eksik-gun-nedenleri": { body: [{ code: "absent", name: "Devamsızlık" }, { code: "strike", name: "Grev" }] },
    "GET /firmalar/12/izin-turleri": { body: [{ code: "sick", name: "İstirahat raporu" }, { code: "annual", name: "Yıllık ücretli izin" }] },
    "GET /firmalar/12/personel/5/puantaj/hesap?year=2026&month=11": { body: { periods: [] } },
    ...handlers,
  });

const openPerson = () => renderApp("/app/f/12/puantaj/5?ay=2026-11");
const section = async (name: string) => within(await screen.findByRole("region", { name }));

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("firmanın ayı, kişilerin günleri, toplamları ve belirsizleriyle açılır", async () => {
  serverWith({ [`GET ${MONTH}`]: month([
    timesheet(),
    timesheet({
      employeeId: 6, firstName: "Burak", days: days({ 3: { kind: "Missing", reason: "Devamsızlık" }, 10: { workedMinutes: 90 } }),
      issues: [{ kind: "LeavePending", isUnclear: true, date: "2026-11-17", entryId: null }],
    }, { workedDays: null, missingDays: 1, premiumDays: 29, overtimeMinutes: 90 }),
    timesheet({ employeeId: 7, firstName: "Can", issues: [{ kind: "MealDaysExceedWorkedDays", isUnclear: false, date: null, entryId: null }] }),
  ], 1) });
  const { user, address } = renderApp("/app/f/12/puantaj?ay=2026-11");

  const [, ayse, burak, can] = await screen.findAllByRole("row");
  expect(within(ayse!).getAllByRole("cell").slice(0, 4).map((cell) => cell.textContent)).toEqual(["21", "0", "0 sa", "30"]);
  expect(within(ayse!).getAllByRole("cell")).toHaveLength(34);
  expect(ayse).not.toHaveTextContent(/Belirsiz|Uyarı/);
  expect(within(burak!).getAllByRole("cell").slice(0, 4).map((cell) => cell.textContent)).toEqual(["?", "1", "1,5 sa", "29"]);
  expect(burak).toHaveTextContent("Belirsiz");
  expect(burak).toHaveTextContent("3 Kasım 2026: Eksik gün, Devamsızlık");
  expect(burak).toHaveTextContent("10 Kasım 2026: Çalıştı, 1,5 saat ek çalışma");
  expect(can).toHaveTextContent("Uyarı");

  await user.click(screen.getByRole("link", { name: "Burak Yılmaz" }));
  expect(address()).toBe("/app/f/12/puantaj/6");
});

test("ay değişir ve adreste kalır; belirsizler süzülür", async () => {
  const server = serverWith({
    [`GET ${MONTH}`]: month([timesheet()], 1),
    "GET /firmalar/12/puantaj?year=2026&month=12&onlyUnclear=false&page=1": month([timesheet({ firstName: "Aralık" })]),
    "GET /firmalar/12/puantaj?year=2026&month=12&onlyUnclear=true&page=1": month([]),
  });
  const { user, router } = renderApp("/app/f/12/puantaj?ay=2026-11");

  await user.click(await screen.findByRole("link", { name: "Aralık 2026" }));
  expect(await screen.findByRole("link", { name: "Aralık Yılmaz" })).toBeInTheDocument();
  expect(router.state.location.search).toBe("?ay=2026-12");

  await user.click(screen.getByRole("checkbox", { name: /Yalnız belirsiz kalanlar/ }));
  expect(await screen.findByRole("heading", { name: "Belirsiz kalan yok" })).toBeInTheDocument();
  expect(server.sent(`GET ${MONTH}`)).toHaveLength(1);
});

test("kişinin ayı toplamları, belirsizleri ve istisnalarıyla görünür", async () => {
  serverWith({ [`GET ${PERSON}`]: { body: timesheet({
    entries: [entry(1, { note: "Haber vermedi" }), entry(2, { kind: "Overtime", startDate: "2026-11-10", endDate: "2026-11-10", minutes: 120, reason: null }), { ...entry(3, { reason: null }), unreadable: true }],
    leaves: [sick, { ...sick, id: 9, status: "Pending", leave: { ...sick.leave, type: "annual" } }],
    issues: [
      { kind: "EntryOverlapsLeave", isUnclear: true, date: "2026-11-05", entryId: 1 },
      { kind: "WorkPatternMissing", isUnclear: true, date: "2026-11-01", entryId: null },
      { kind: "MealDaysExceedWorkedDays", isUnclear: false, date: null, entryId: null },
    ],
  }, { premiumDays: null, mealDays: 24, mealDaysEntered: true, missingByReason: [{ reason: { code: "absent", name: "Devamsızlık" }, days: 1 }, { reason: { code: "sick", name: "İstirahat" }, days: 5 }] }) } });
  openPerson();

  const totals = await section("Ay toplamı");
  expect(totals.getByText("Prim günü").parentElement).toHaveTextContent("Prim günü?");
  expect(totals.getByText("Yemek günü").parentElement).toHaveTextContent("Yemek günü24");
  expect(totals.getByText("Eksik gün").parentElement).toHaveTextContent("1 Devamsızlık, 5 İstirahat");
  const unclear = await section("Belirsiz kalanlar");
  expect(unclear.getAllByRole("listitem")[0]).toHaveTextContent("5 Kasım 2026: Aynı günde hem izin");
  expect(unclear.getByRole("link", { name: "Çalışma düzenini aç" })).toHaveAttribute("href", "/app/f/12/calisma-duzeni");
  expect((await section("Uyarılar")).getByRole("listitem")).toHaveTextContent("Yemek günü, çalışılan günden çok.");

  const rows = (await section("İstisnalar")).getAllByRole("listitem");
  await waitFor(() => expect(rows[3]).toHaveTextContent(/İstirahat raporu.*5 Kasım 2026 - 9 Kasım 2026/));
  expect(rows[0]).toHaveTextContent(/Eksik gün.*3 Kasım 2026.*Haber vermedi/);
  expect(rows[1]).toHaveTextContent("Fazla çalışma10 Kasım 2026, 2 saat");
  expect(rows[2]).toHaveTextContent("Okunamıyor");
  expect(within(rows[2]!).queryByRole("button", { name: /Düzelt/ })).toBeNull();
  expect(rows[4]).toHaveTextContent("Onay bekliyor");
  expect(within(rows[4]!).queryByRole("button")).toBeNull();
});

test("eksik gün yazılır; ay tazelenir, yanıtı gelmeyen istek aynı numarayla yinelenir", async () => {
  let saved = false;
  let failing = true;
  const server = serverWith({
    [`GET ${PERSON}`]: () => ({ body: saved ? timesheet({ entries: [entry(1, {})] }, { premiumDays: 29 }) : timesheet() }),
    [`POST ${ENTRIES}`]: () => {
      if (failing) return { status: 500 };
      saved = true;
      return { body: entry(1, {}) };
    },
  });
  const { user } = openPerson();
  await user.click(await screen.findByRole("button", { name: "İstisna yaz" }));
  const form = await section("İstisna yaz");
  await user.selectOptions(await form.findByLabelText("Neden"), await form.findByRole("option", { name: "Devamsızlık" }));
  await user.type(form.getByLabelText("İlk gün"), "2026-11-03");
  await user.type(form.getByLabelText("Son gün"), "2026-11-04");
  await user.click(form.getByRole("button", { name: "Kaydet" }));
  expect(await form.findByRole("alert")).toHaveTextContent("ikinci bir kayıt oluşmaz");

  failing = false;
  await user.click(form.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Kaydedildi.")).toBeInTheDocument();
  expect((await section("Ay toplamı")).getByText("Prim günü").parentElement).toHaveTextContent("29");

  const [first, second] = server.sent(`POST ${ENTRIES}`).map((call) => call.body as { requestId: string; entry: EntryDetails; replaced: null });
  expect(second).toEqual(first);
  expect(first!.replaced).toBeNull();
  expect(first!.entry).toEqual({ kind: "Absence", startDate: "2026-11-03", endDate: "2026-11-04", minutes: null, mealDays: null, reason: "absent", note: null });
});

test.each([
  ["Fazla çalışma", "Süre (saat)", "1,5", { kind: "Overtime", minutes: 90, startDate: "2026-11-10", endDate: "2026-11-10" }],
  ["Yemek günü", "Yemek verilen gün", "24", { kind: "MealDays", mealDays: 24, startDate: "2026-11-01", endDate: "2026-11-30" }],
])("%s yalnız kendi alanlarıyla gider", async (kind, box, value, sent) => {
  const server = serverWith({ [`GET ${PERSON}`]: { body: timesheet() }, [`POST ${ENTRIES}`]: { body: entry(1, {}) } });
  const { user } = openPerson();
  await user.click(await screen.findByRole("button", { name: "İstisna yaz" }));
  // Önce başka türe yazılan değer, gizlenince gönderilmez.
  await user.selectOptions(await screen.findByLabelText("Neden"), await screen.findByRole("option", { name: "Grev" }));
  await user.selectOptions(screen.getByLabelText("Ne yazılacak?"), kind);
  if (kind !== "Yemek günü") await user.type(screen.getByLabelText("Gün"), "2026-11-10");
  await user.type(screen.getByLabelText(box), value);
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByText("Kaydedildi.");

  expect(server.sent(`POST ${ENTRIES}`)[0]!.body).toMatchObject({ entry: { reason: null, minutes: null, mealDays: null, ...sent } });
});

test("rapor kendi ucuna gider; hata kutusunun altında görünür, iptali onay ister", async () => {
  let refused = true;
  const server = serverWith({
    [`GET ${PERSON}`]: { body: timesheet({ leaves: [sick] }) },
    "POST /firmalar/12/personel/5/raporlar": () => (refused
      ? problem(400, "Geçersiz", { errors: { "Leave.EndDate": ["İznin son günü ilk gününden önce olamaz."] } })
      : { body: {} }),
    "POST /firmalar/12/personel/5/izinler/8/iptal": { body: {} },
  });
  const { user } = openPerson();
  await user.click(await screen.findByRole("button", { name: "İstisna yaz" }));
  await user.selectOptions(await screen.findByLabelText("Ne yazılacak?"), "İstirahat raporu");
  await user.type(screen.getByLabelText("İlk gün"), "2026-11-12");
  await user.type(screen.getByLabelText("Son gün"), "2026-11-11");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("önce olamaz");
  expect(screen.getByLabelText("Son gün")).toHaveFocus();

  refused = false;
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByText("Kaydedildi.");
  expect(server.sent("POST /firmalar/12/personel/5/raporlar")[1]!.body).toMatchObject({ startDate: "2026-11-12", endDate: "2026-11-11" });

  await user.click(await screen.findByRole("button", { name: /^İptal et: İstirahat raporu/ }));
  expect(server.sent("POST /firmalar/12/personel/5/izinler/8/iptal")).toHaveLength(0);
  await user.click(screen.getByRole("button", { name: "İptal et" }));
  expect(await screen.findByText("Rapor iptal edildi.")).toBeInTheDocument();
  expect(server.sent("POST /firmalar/12/personel/5/izinler/8/iptal")[0]!.body).toEqual({ version: "s8", reason: null });
});

test("düzeltme eskisinin yerine geçer, çakışmada güncel aya dönülür; geri alma onay ister", async () => {
  const overtime = entry(2, { kind: "Overtime", startDate: "2026-11-10", endDate: "2026-11-10", minutes: 90, reason: null });
  const server = serverWith({
    [`GET ${PERSON}`]: { body: timesheet({ entries: [overtime] }) },
    [`POST ${ENTRIES}`]: problem(409, "Bu kayıt siz bakarken değişti.", { code: "record_changed" }),
    [`POST ${ENTRIES}/2/geri-al`]: { status: 204 },
  });
  const { user } = openPerson();
  await user.click(await screen.findByRole("button", { name: /^Düzelt: Fazla çalışma/ }));
  expect(screen.getByLabelText("Süre (saat)")).toHaveValue("1,5");
  expect(screen.getByLabelText("Ne yazılacak?")).toBeDisabled();
  await user.clear(screen.getByLabelText("Süre (saat)"));
  await user.type(screen.getByLabelText("Süre (saat)"), "iki");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Süreyi 1,5 gibi yazın.")).toBeInTheDocument();
  expect(server.sent(`POST ${ENTRIES}`)).toHaveLength(0);

  await user.clear(screen.getByLabelText("Süre (saat)"));
  await user.type(screen.getByLabelText("Süre (saat)"), "2");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("siz bakarken değişti");
  expect(server.sent(`POST ${ENTRIES}`)[0]!.body).toMatchObject({ entry: { minutes: 120 }, replaced: { id: 2, version: "s2" } });

  await user.click(screen.getByRole("button", { name: "Güncel aya dön" }));
  await user.click(await screen.findByRole("button", { name: /^Geri al: Fazla çalışma/ }));
  await user.click(screen.getByRole("button", { name: "Geri al" }));
  expect(await screen.findByText("Kayıt geri alındı.")).toBeInTheDocument();
  expect(server.sent(`POST ${ENTRIES}/2/geri-al`)[0]!.body).toEqual({ version: "s2" });
});

test("bu firmada olmayan personelin puantajı açılmaz", async () => {
  serverWith({ [`GET ${PERSON}`]: problem(404, "Personel bulunamadı.") });
  openPerson();
  expect(await screen.findByRole("heading", { name: "Personel bulunamadı" })).toBeInTheDocument();
});

test("tatilleri bilinmeyen ayda nedeni yazar, önceki aya dönülebilir", async () => {
  serverWith({
    "GET /firmalar/12/personel/5/puantaj?year=2032&month=1": problem(400, "Doğrulama hatası.", { errors: { Year: ["Puantaj yalnız 2025-2031 yıllarında tutulur."] } }),
    "GET /firmalar/12/personel/5/puantaj?year=2031&month=12": { body: timesheet() },
  });
  const { user } = renderApp("/app/f/12/puantaj/5?ay=2032-01");

  expect(await screen.findByText("Puantaj yalnız 2025-2031 yıllarında tutulur.")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Yeniden dene" })).toBeNull();
  await user.click(screen.getByRole("link", { name: "Önceki yıl: 2031" }));
  await user.click(screen.getByRole("link", { name: /^Aralık 2031/ }));
  expect(await screen.findByRole("heading", { name: /Ayşe Yılmaz/ })).toBeInTheDocument();
});

const closing = { closedAtUtc: "2026-12-02T07:30:00Z", closedBy: "Defne Ak" };

test("kapalı ay firmanın ve kişinin ekranında söylenir, istisna yazılamaz", async () => {
  const { body } = month([timesheet()]);
  serverWith({
    [`GET ${MONTH}`]: { body: { ...body, closing } },
    [`GET ${PERSON}`]: { body: timesheet({ closing, entries: [entry(1, {})], leaves: [sick] }) },
  });
  const { user } = renderApp("/app/f/12/puantaj?ay=2026-11");

  expect(await screen.findByText("Kasım 2026 kapalı")).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Kapanışı aç" })).toHaveAttribute("href", "/app/f/12/ay-kapanisi?ay=2026-11");
  await user.click(screen.getByRole("link", { name: "Ayşe Yılmaz" }));
  const entries = within(await screen.findByRole("region", { name: "İstisnalar" }));
  expect(entries.getByText("Eksik gün")).toBeInTheDocument();
  expect(await entries.findByText("İstirahat raporu")).toBeInTheDocument();
  expect(entries.queryByRole("button")).toBeNull();
  expect(screen.getByText(/kayıt yazılamaz/)).toBeInTheDocument();
});

test("kapanıştan sonra eklenen kişiye ayda olmadığı kendi puantajında ve sayfasında söylenir", async () => {
  serverWith({
    [`GET ${PERSON}`]: { body: timesheet({ closing, isLeftOut: true }) },
    "GET /firmalar/12/personel/5": { body: { id: 5, version: "AAE=", pastEmployments: [], employee: { firstName: "Ayşe", lastName: "Yılmaz", hireDate: "2026-11-16", terminationDate: null } } },
    "GET /firmalar/12/personel/5/disinda-kaldigi-aylar": { body: ["2026-11-01"] },
  });
  const view = renderApp("/app/f/12/puantaj/5?ay=2026-11");
  expect(await screen.findByText(/Bu kişi ay kapatıldıktan sonra eklendi, kapanan ayda yok/)).toBeInTheDocument();
  view.unmount();

  renderApp("/app/f/12/personel/5");
  expect(await screen.findByText(/aşağıdaki aylar kapatıldıktan sonra eklendi/)).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Kasım 2026" })).toHaveAttribute("href", "/app/f/12/ay-kapanisi?ay=2026-11");
});

test("saat ve ay çevrimleri", () => {
  expect(formatHours(90)).toBe("1,5");
  expect([addMonths("2026-12", 1), addMonths("2026-01", -1)]).toEqual(["2027-01", "2025-12"]);
  expect([lastDay("2026-11"), lastDay("2028-02"), lastDay("2026-12")]).toEqual(["2026-11-30", "2028-02-29", "2026-12-31"]);
});
