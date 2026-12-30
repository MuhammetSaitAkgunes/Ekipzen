import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import type { ClosingItem, MonthClosing, YearMonth } from "../api/closings";
import { startSession } from "../api/session";
import { addMonths, formatMonth } from "../puantaj/month";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { today } from "../ui/dates";

const ROOT = "/firmalar/12/ay-kapanislari";
const NOVEMBER = `${ROOT}/2026-11-01`;
const ayse = { id: 5, firstName: "Ayşe", lastName: "Yılmaz" };
const burak = { id: 6, firstName: "Burak", lastName: "Kaya" };

const item = (extra: Partial<ClosingItem>): ClosingItem => ({ person: ayse, issue: null, notice: null, gap: null, date: null, count: null, isBlocker: false, ...extra });
const open: MonthClosing = { state: "Open", people: 2, fingerprint: "ozet-1", items: [], movements: [], laterChanges: [], history: [] };
const record = { id: 7, closedAtUtc: "2026-12-02T07:30:00Z", closedBy: "Defne Ak", people: 2, reopening: null };
const closed: MonthClosing = { ...open, state: "Closed", fingerprint: null, history: [record] };
const year = (states: Partial<Record<number, YearMonth["state"]>> = {}): YearMonth[] =>
  Array.from({ length: 12 }, (_, index) => ({ month: index + 1, state: states[index + 1] ?? "Open", closedAtUtc: null, closedBy: null }));

const serverWith = (handlers: Parameters<typeof fakeServer>[0], role = "CompanyAdmin") =>
  fakeServer({
    "GET /firmalar": { body: [{ id: 12, name: "Defne A.Ş.", role, available: true }] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role } },
    [`GET ${ROOT}?year=2026`]: { body: year({ 10: "Closed", 12: "NotFinished" }) },
    [`GET ${ROOT}?year=2027`]: { body: year() },
    ...handlers,
  });

const section = async (name: string) => within(await screen.findByRole("region", { name }));

beforeEach(() => startSession(sessionOf(person("defne"))));

test("engelleyen ve uyarı ayrı listelenir, her satır düzeltildiği ekrana gider, engel varken kapatılamaz", async () => {
  serverWith({ [`GET ${NOVEMBER}`]: { body: {
    ...open, fingerprint: null,
    items: [
      item({ issue: "LeavePending", date: "2026-11-03", isBlocker: true }), item({ issue: "EntryOverlapsLeave", date: "2026-11-05", isBlocker: true }),
      item({ person: burak, gap: "WageMissing", date: "2026-11-16" }), item({ person: burak, gap: "RequiredDocuments", count: 2 }),
      item({ person: burak, notice: "RestWorkBeyondDay" }), item({ person: burak, notice: "EmployeeRuleLapsed" }),
    ],
    movements: [{ person: burak, hiredOn: "2026-11-16", leftOn: "2026-11-27" }],
  } } });
  renderApp("/app/f/12/ay-kapanisi?ay=2026-11");

  const blockers = await section("Önce düzeltilecekler");
  const [leave, overlap] = blockers.getAllByRole("listitem");
  expect(leave).toHaveTextContent("Ayşe Yılmazİzni onay bekliyor3 Kas");
  expect(overlap).toHaveTextContent("Aynı güne hem izin hem puantaj yazılmış5 Kas");
  expect(blockers.getByRole("link", { name: "İzne git: Ayşe Yılmaz" })).toHaveAttribute("href", "/app/f/12/izinler");
  expect(blockers.getByRole("link", { name: "Puantaja git: Ayşe Yılmaz" })).toHaveAttribute("href", "/app/f/12/puantaj/5?ay=2026-11");
  const warnings = await section("Uyarılar");
  const [onCard, onTimesheet] = warnings.getAllByRole("listitem");
  expect(onCard).toHaveTextContent("Burak Kaya16 Kas girişli dönem: Ücreti girilmemiş2 belgesi eksik ya da dolmuşÖnceki dönemin hesap kuralı artık sayılmıyor");
  expect(onTimesheet).toHaveTextContent("Tatilde günlük süre aşılmış, aşan saat hesapta yok");
  expect(warnings.getByRole("link", { name: "Kartı aç: Burak Kaya" })).toHaveAttribute("href", "/app/f/12/personel/6");
  expect((await section("İşe girenler ve ayrılanlar")).getByRole("link", { name: /Burak Kaya.*16 Kas girdi.*27 Kas ayrıldı/ })).toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Ayı kapat" })).toBeDisabled();
  expect(await screen.findByRole("link", { name: "Ekim 2026, Kapalı" })).toHaveAttribute("href", "/app/f/12/ay-kapanisi?ay=2026-10");
});

test("firma yetkilisi gördüğü listeyi onaylar; yanıtı gelmeyen istek aynı numarayla yinelenir", async () => {
  let current = open;
  let tries = 0;
  const server = serverWith({
    [`GET ${NOVEMBER}`]: () => ({ body: current }),
    [`POST ${NOVEMBER}/kapat`]: () => {
      if (++tries === 1) return problem(503, "Şu an ulaşılamıyor.");
      current = closed;
      return { status: 204 };
    },
  });
  const { user } = renderApp("/app/f/12/ay-kapanisi?ay=2026-11");

  await user.click(await screen.findByRole("button", { name: "Ayı kapat" }));
  expect(within(screen.getByRole("dialog", { name: "Kasım 2026 kapatılsın mı?" })).getByText("2 kişinin sayıları donar.")).toBeInTheDocument();
  expect(server.sent(`POST ${NOVEMBER}/kapat`)).toHaveLength(0);
  await user.click(screen.getByRole("button", { name: "Onaylıyorum, kapat" }));
  expect(await screen.findByText("Şu an ulaşılamıyor.")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Onaylıyorum, kapat" }));

  expect(await screen.findByText("Kasım 2026 kapatıldı.")).toBeInTheDocument();
  expect(screen.queryByRole("dialog")).toBeNull();
  expect(screen.getByRole("heading", { name: "2 kişinin sayıları donduruldu" }).parentElement).toHaveTextContent("Defne Ak kapattı2 Aralık 2026 10:30");
  const [first, second] = server.sent(`POST ${NOVEMBER}/kapat`).map(({ body }) => body as { requestId: string; fingerprint: string });
  expect(first!.fingerprint).toBe("ozet-1");
  expect(second).toEqual(first);
});

test("listeye bakılırken sayılar değiştiyse güncel liste gelir ve yeniden onay istenir", async () => {
  let current = open;
  const server = serverWith({
    [`GET ${NOVEMBER}`]: () => ({ body: current }),
    [`POST ${NOVEMBER}/kapat`]: () => {
      current = { ...open, fingerprint: "ozet-2", people: 3 };
      return problem(409, "Ay kapatılmadı: siz listeye bakarken bu ayın sayıları değişti.", { code: "record_changed" });
    },
  });
  const { user } = renderApp("/app/f/12/ay-kapanisi?ay=2026-11");
  await user.click(await screen.findByRole("button", { name: "Ayı kapat" }));
  await user.click(screen.getByRole("button", { name: "Onaylıyorum, kapat" }));

  expect(await screen.findByText(/bu ayın sayıları değişti/)).toBeInTheDocument();
  await user.click(await screen.findByRole("button", { name: "Ayı kapat" }));
  expect(screen.getByText("3 kişinin sayıları donar.")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Onaylıyorum, kapat" }));
  await waitFor(() => expect(server.sent(`POST ${NOVEMBER}/kapat`)).toHaveLength(2));
  const all = server.sent(`POST ${NOVEMBER}/kapat`).map(({ body }) => body as { requestId: string; fingerprint: string });
  expect(all.map(({ fingerprint }) => fingerprint)).toEqual(["ozet-1", "ozet-2"]);
  expect(all[0]!.requestId).not.toBe(all[1]!.requestId);
});

test("müşavir kapatamaz, gerekçeyle geri açar; onay düşer ve geçmiş kalır", async () => {
  let current = closed;
  const server = serverWith({
    [`GET ${NOVEMBER}`]: () => ({ body: current }),
    [`POST ${NOVEMBER}/geri-ac`]: ({ body }) => {
      const { reason } = body as { reason: string };
      if (reason === "") return problem(400, "Doğrulama hatası.", { errors: { Reason: ["Ayın neden geri açıldığı yazılmalı."] } });
      current = { ...open, state: "Reopened", history: [{ ...record, reopening: { atUtc: "2026-12-05T09:00:00Z", by: "Mert Can", role: "Advisor", reason } }] };
      return { status: 204 };
    },
  }, "Advisor");
  const { user } = renderApp("/app/f/12/ay-kapanisi?ay=2026-11");

  await user.click(await screen.findByRole("button", { name: "Ayı geri aç" }));
  await user.click(screen.getByRole("button", { name: "Geri aç" }));
  expect(await screen.findByText("Ayın neden geri açıldığı yazılmalı.")).toBeInTheDocument();
  await user.type(screen.getByLabelText("Neden geri açılıyor?"), "Rapor geç geldi");
  await user.click(screen.getByRole("button", { name: "Geri aç" }));

  expect(await screen.findByText("Kasım 2026 geri açıldı.")).toBeInTheDocument();
  expect(server.sent(`POST ${NOVEMBER}/geri-ac`)[1]!.body).toEqual({ closingId: 7, reason: "Rapor geç geldi" });
  const history = await section("Geçmiş");
  expect(history.getByText("Defne Ak kapattı").closest("li")).toHaveTextContent("2 Aralık 2026 10:30 · 2 kişi");
  expect(history.getByText("Mert Can geri açtı").closest("li")).toHaveTextContent("5 Aralık 2026 12:00 · mali müşavirGerekçe: Rapor geç geldi");
  expect(screen.getByText("Ayı firmanın yetkilisi kapatır.")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Ayı kapat" })).toBeNull();
});

test("menüden biten son ay açılır; kapanıştan sonra değişenler söylenir", async () => {
  const last = addMonths(today().slice(0, 7), -1);
  serverWith({ [`GET ${ROOT}/${last}-01`]: { body: {
    ...closed, laterChanges: [{ person: burak, change: "EmployeeAdded" }, { person: ayse, change: "WorkTypeChanged" }, { person: ayse, change: "HireDateChanged" }],
  } }, [`GET ${ROOT}?year=${last.slice(0, 4)}`]: { body: year() } });
  const { user } = renderApp("/app/f/12");
  await user.click(await screen.findByRole("link", { name: "Ay kapanışı" }));

  const changes = await section("Kapanıştan sonra değişenler");
  expect(changes.getByText(/bu ayda yok/).closest("li")).toHaveTextContent("Burak Kaya");
  expect(changes.getByText(/İşe giriş tarihi değişti/).closest("li")).toHaveTextContent("Ayşe Yılmaz");
  expect(changes.getAllByRole("link", { name: "Kartı aç: Ayşe Yılmaz" })[0]).toHaveAttribute("href", "/app/f/12/personel/5");
  expect(within(screen.getByRole("navigation", { name: "Ay" })).getByText(formatMonth(last))).toBeInTheDocument();
});

test("bitmemiş ayda onay düğmesi yoktur, nedeni yazar", async () => {
  serverWith({ [`GET ${NOVEMBER}`]: { body: { ...open, state: "NotFinished", fingerprint: null, items: [item({ person: null, gap: "MonthNotFinished", isBlocker: true })] } } });
  renderApp("/app/f/12/ay-kapanisi?ay=2026-11");

  expect(await screen.findByText("Son günü geçince kapatılabilir")).toBeInTheDocument();
  expect(screen.getByText("Ay bitmedi")).toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Ayı kapat" })).toBeDisabled();
  expect(screen.queryByText(/kişi hazır/)).toBeNull();
});

test("üst alan hazır kişileri ve işleri listeden sayar; aynı kişinin iki engeli bir kişi sayılır", async () => {
  serverWith({ [`GET ${NOVEMBER}`]: { body: {
    ...open, people: 5, fingerprint: null,
    items: [
      item({ issue: "LeavePending", date: "2026-11-03", isBlocker: true }), item({ issue: "LeavePending", date: "2026-11-20", isBlocker: true }),
      item({ person: burak, issue: "WorkPatternMissing", date: "2026-11-23", isBlocker: true }), item({ person: burak, gap: "WageMissing" }),
    ],
  } } });
  renderApp("/app/f/12/ay-kapanisi?ay=2026-11");

  expect((await screen.findByText(/kişi hazır/)).closest("p")).toHaveTextContent("3 / 5kişi hazır");
  const why = within(screen.getByRole("heading", { name: "Kapatmayı durduran işler" }).parentElement!);
  expect(why.getAllByRole("listitem").map((line) => line.textContent)).toEqual(["2 izin onay bekliyor", "1 çalışma düzeni girilmemiş"]);
  expect((await section("Önce düzeltilecekler")).getAllByRole("link")).toHaveLength(2);
});

test("engel yoksa ay kapatılmaya hazırdır; son onay duran uyarıları kimde olduklarıyla sayar", async () => {
  serverWith({ [`GET ${NOVEMBER}`]: { body: { ...open, items: [item({ gap: "WageMissing" }), item({ person: burak, gap: "RequiredDocuments", count: 1 })] } } });
  const { user } = renderApp("/app/f/12/ay-kapanisi?ay=2026-11");

  expect(await screen.findByRole("link", { name: "Kasım 2026, Kapatılmaya hazır" })).toHaveAttribute("aria-current", "true");
  expect(screen.getByText("2 uyarı var")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Ayı kapat" }));
  expect(screen.getByText("2 uyarı duruyor: Ayşe Yılmaz, Burak Kaya.")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Vazgeç" }));
  expect(screen.queryByRole("dialog")).toBeNull();
});

test("ayda iki dönemi olanın hangi dönemi kastedildiği, girdiği ve ayrıldığı gün yazar", async () => {
  serverWith({ [`GET ${NOVEMBER}`]: { body: {
    ...open,
    items: [item({ gap: "TerminationReasonMissing", date: "2026-11-12" }), item({ gap: "InsuranceMissing", date: "2026-11-14" })],
    movements: [{ person: ayse, hiredOn: null, leftOn: "2026-11-04" }, { person: ayse, hiredOn: "2026-11-14", leftOn: null }],
  } } });
  renderApp("/app/f/12/ay-kapanisi?ay=2026-11");

  const warnings = await section("Uyarılar");
  expect(warnings.getByText("12 Kas girişli dönem: Ayrılış nedeni seçilmemiş")).toBeInTheDocument();
  expect(warnings.getByText("14 Kas girişli dönem: Sigorta durumu girilmemiş")).toBeInTheDocument();
  const movements = (await section("İşe girenler ve ayrılanlar")).getAllByRole("listitem");
  expect(movements[0]).toHaveTextContent("4 Kas ayrıldı");
  expect(movements[1]).toHaveTextContent("14 Kas girdi");
});
