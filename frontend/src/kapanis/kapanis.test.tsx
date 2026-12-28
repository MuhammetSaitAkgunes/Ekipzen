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
  expect(blockers.getByRole("heading", { name: "Önce düzeltilecekler (2)" })).toBeInTheDocument();
  expect(blockers.getByText(/3 Kasım 2026: Onay bekleyen izin var/)).toBeInTheDocument();
  expect(blockers.getByRole("link", { name: "İzinleri aç" })).toHaveAttribute("href", "/app/f/12/izinler");
  expect(blockers.getByRole("link", { name: "Puantajını aç" })).toHaveAttribute("href", "/app/f/12/puantaj/5?ay=2026-11");
  const warnings = await section("Uyarılar");
  expect(warnings.getByText(/16 Kasım 2026 girişli dönem: Bu ay geçerli ücreti girilmemiş/)).toBeInTheDocument();
  expect(warnings.getByText(/süresi dolmuş\. \(2 belge\)/)).toBeInTheDocument();
  expect(warnings.getAllByRole("link", { name: "Kişinin sayfasını aç" })[0]).toHaveAttribute("href", "/app/f/12/personel/6");
  expect((await section("Girenler ve ayrılanlar")).getByText(/16 Kasım 2026 günü işe girdi, 27 Kasım 2026 son çalışma günü/)).toBeInTheDocument();
  expect(screen.getByText("Önce düzeltilecekler listesi boşalınca kapatılabilir.")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Ayı onayla ve kapat" })).toBeNull();
  const months = await section("2026 ayları");
  expect(months.getByRole("link", { name: "Ekim 2026" }).closest("li")).toHaveTextContent("Kapalı");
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

  await user.click(await screen.findByRole("button", { name: "Ayı onayla ve kapat" }));
  expect(screen.getByText(/Kasım 2026, 2 personelin sayılarıyla kapatılacak/)).toBeInTheDocument();
  expect(server.sent(`POST ${NOVEMBER}/kapat`)).toHaveLength(0);
  await user.click(screen.getByRole("button", { name: "Onaylıyorum, kapat" }));
  expect(await screen.findByText("Şu an ulaşılamıyor.")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Onaylıyorum, kapat" }));

  expect(await screen.findByText("Kasım 2026 kapatıldı.")).toBeInTheDocument();
  expect(screen.getByText("Defne Ak 2 Aralık 2026 10:30 tarihinde onaylayıp kapattı. 2 personelin ayı donduruldu.")).toBeInTheDocument();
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
  await user.click(await screen.findByRole("button", { name: "Ayı onayla ve kapat" }));
  await user.click(screen.getByRole("button", { name: "Onaylıyorum, kapat" }));

  expect(await screen.findByText(/bu ayın sayıları değişti/)).toBeInTheDocument();
  await user.click(await screen.findByRole("button", { name: "Ayı onayla ve kapat" }));
  expect(screen.getByText(/3 personelin sayılarıyla kapatılacak/)).toBeInTheDocument();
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
  await user.type(screen.getByLabelText("Neden geri açılıyor"), "Rapor geç geldi");
  await user.click(screen.getByRole("button", { name: "Geri aç" }));

  expect(await screen.findByText("Kasım 2026 geri açıldı.")).toBeInTheDocument();
  expect(server.sent(`POST ${NOVEMBER}/geri-ac`)[1]!.body).toEqual({ closingId: 7, reason: "Rapor geç geldi" });
  const history = await section("Geçmiş");
  expect(history.getByText("2 Aralık 2026 10:30: Defne Ak onaylayıp kapattı (2 personel).")).toBeInTheDocument();
  expect(history.getByText("5 Aralık 2026 12:00: Mert Can (mali müşavir) geri açtı, onay düştü.")).toBeInTheDocument();
  expect(history.getByText("Gerekçe: Rapor geç geldi")).toBeInTheDocument();
  expect(screen.getByText("Ayı firmanın yetkilisi onaylayıp kapatır.")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Ayı onayla ve kapat" })).toBeNull();
});

test("menüden biten son ay açılır; kapanıştan sonra değişenler söylenir", async () => {
  const last = addMonths(today().slice(0, 7), -1);
  serverWith({ [`GET ${ROOT}/${last}-01`]: { body: {
    ...closed, laterChanges: [{ person: burak, change: "EmployeeAdded" }, { person: ayse, change: "WorkTypeChanged" }, { person: ayse, change: "HireDateChanged" }],
  } }, [`GET ${ROOT}?year=${last.slice(0, 4)}`]: { body: year() } });
  const { user } = renderApp("/app/f/12");
  await user.click(await screen.findByRole("link", { name: "Ay kapanışı" }));

  const changes = await section("Kapanıştan sonra değişenler");
  expect(changes.getByText(/kapanan ayda yok/).closest("li")).toHaveTextContent("Burak Kaya");
  expect(changes.getByText(/işe giriş tarihi değişti/).closest("li")).toHaveTextContent("Ayşe Yılmaz");
  expect(changes.getAllByRole("link", { name: "Ayşe Yılmaz" })[0]).toHaveAttribute("href", "/app/f/12/personel/5");
  expect(within(screen.getByRole("navigation", { name: "Ay" })).getByText(formatMonth(last))).toBeInTheDocument();
});

test("bitmemiş ayda onay düğmesi yoktur, nedeni yazar", async () => {
  serverWith({ [`GET ${NOVEMBER}`]: { body: { ...open, state: "NotFinished", fingerprint: null, items: [item({ person: null, gap: "MonthNotFinished", isBlocker: true })] } } });
  renderApp("/app/f/12/ay-kapanisi?ay=2026-11");

  expect(await screen.findByText(/Ay daha bitmedi\. Son günü geçince kapatılabilir/)).toBeInTheDocument();
  expect(screen.getByText("Ay bitince kapatılabilir. Liste şimdiden düzeltilebilir.")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Ayı onayla ve kapat" })).toBeNull();
});
