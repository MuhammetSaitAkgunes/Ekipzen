import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, test } from "vitest";
import type { AppliedRate, PayItemInfo, PayrollStatus, PayrollStatuses, PayRule, PayRules, PeriodPay, Wage } from "../api/pay";
import { startSession } from "../api/session";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { today } from "../ui/dates";
import { payItems } from "./labels";

const FIRM = "/firmalar/12/hesap-kurallari";
const PERSON = "/firmalar/12/personel/5";
const thisYear = today().slice(0, 4);
const thisMonth = `${today().slice(0, 7)}-01`;

const law = { title: "4857 sayılı İş Kanunu md. 41", url: "https://ornek.test/kanun" };
const items: PayItemInfo[] = [
  { item: "Overtime", limit: "AtLeast", law: 1.5, sources: [law] },
  { item: "ExtraHours", limit: "AtLeast", law: 1.25, sources: [law] },
  { item: "RestDayWork", limit: "AtLeast", law: 1.5, sources: [] },
  { item: "HolidayWork", limit: "AtLeast", law: 1, sources: [] },
  { item: "MonthlyHours", limit: "AtMost", law: 225, sources: [] },
  { item: "DailyMeal", limit: "None", law: null, sources: [] },
];
const fromLaw = items.flatMap(({ item, law: value }): AppliedRate[] => (value === null ? [] : [{ item, value, source: "Law" }]));
const rule = (effectiveFrom: string, values: PayRule["values"], extra: Partial<PayRule> = {}): PayRule => ({ effectiveFrom, version: `s-${effectiveFrom}`, isCurrent: false, values, ...extra });
const wage = (effectiveFrom: string, extra: Partial<Wage> = {}): Wage => ({ effectiveFrom, version: `u-${effectiveFrom}`, isCurrent: false, amount: 45_000, basis: "Net", ...extra });

const emptyRules: PayRules = { applied: fromLaw, rules: [], rehires: [] };
const card = {
  id: 5, version: "AAE=", pastEmployments: [],
  employee: { firstName: "Ayşe", lastName: "Yılmaz", hireDate: "2025-01-06", terminationDate: null },
};

const serverWith = (handlers: Parameters<typeof fakeServer>[0]) =>
  fakeServer({
    "GET /firmalar": { body: [{ id: 12, name: "Defne A.Ş.", role: "CompanyAdmin", available: true }] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "CompanyAdmin" } },
    "GET /firmalar/12/hesap-kalemleri": { body: items },
    [`GET ${FIRM}`]: { body: emptyRules },
    [`GET ${PERSON}`]: { body: card },
    [`GET ${PERSON}/hesap-kurallari`]: { body: emptyRules },
    [`GET ${PERSON}/ucretler`]: { body: { rehires: [], wages: [] } },
    [`GET ${PERSON}/sigorta-durumu`]: { body: { rehires: [], statuses: [] } },
    "GET /firmalar/12/personel/kodlar": { body: { terminationReasons: [], incentives: [{ code: "00000", name: "Teşvik yok" }, { code: "05510", name: "Puan indirimi" }] } },
    ...handlers,
  });

const section = async (name: string) => within(await screen.findByRole("region", { name }));

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("firma kuralı menüden açılır, eklenir ve geçerli değer kaynağıyla görünür", async () => {
  let current = emptyRules;
  const server = serverWith({
    [`GET ${FIRM}`]: () => ({ body: current }),
    [`PUT ${FIRM}/${thisYear}-01-01`]: () => {
      current = {
        applied: fromLaw.map((rate) => (rate.item === "Overtime" ? { ...rate, value: 2, source: "Company" } : rate)),
        rules: [rule(`${thisYear}-01-01`, [{ item: "Overtime", value: 2 }, { item: "DailyMeal", value: 212.5 }], { isCurrent: true })],
        rehires: [],
      };
      return { status: 204 };
    },
  });
  const { user } = renderApp("/app/f/12");
  await user.click(await screen.findByRole("link", { name: "Hesap kuralları" }));

  expect(await screen.findByRole("row", { name: /^Fazla çalışma Saat ücreti × 1,5 Yasal değer En az 1,5\./ })).toBeInTheDocument();
  expect(screen.getByRole("row", { name: /^Aylık çalışma saati 225 saat Yasal değer En çok 225\./ })).toBeInTheDocument();
  expect(screen.getByRole("row", { name: /^Günlük yemek tutarı \(KDV hariç\) Yazılmadı Yok Yasal sınırı yok\./ })).toBeInTheDocument();
  expect(screen.getAllByRole("link", { name: law.title })[0]).toHaveAttribute("href", law.url);

  await user.click(screen.getByRole("button", { name: "Hesap kuralı ekle" }));
  await user.type(screen.getByLabelText("Fazla çalışma"), "2");
  await user.type(screen.getByLabelText("Günlük yemek tutarı (KDV hariç)"), "212,50");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByText("Hesap kuralı kaydedildi.")).toBeInTheDocument();
  expect(server.sent(`PUT ${FIRM}/${thisYear}-01-01`)[0]!.body).toEqual({
    version: null, values: [{ item: "Overtime", value: "2" }, { item: "DailyMeal", value: "212.50" }],
  });
  expect(screen.getByRole("row", { name: /^Fazla çalışma Saat ücreti × 2 Firma kuralı/ })).toBeInTheDocument();
  expect(screen.getByText("Fazla çalışma: Saat ücreti × 2. Günlük yemek tutarı (KDV hariç): 212,50 TL")).toBeInTheDocument();
});

test("yeni kural geçerli olanın değerleriyle açılır; kanunun altındaki değer kutusunun altında reddedilir", async () => {
  const current = rule("2026-01-01", [{ item: "Overtime", value: 1.75 }, { item: "DailyMeal", value: 200 }], { isCurrent: true });
  const refusal = "Fazla çalışma en az 1,5 olabilir. Dayanak: 4857 sayılı İş Kanunu md. 41.";
  const server = serverWith({
    [`GET ${FIRM}`]: { body: { applied: fromLaw, rules: [current], rehires: [] } },
    [`PUT ${FIRM}/${thisMonth}`]: problem(400, "Doğrulama hatası.", { errors: { Overtime: [refusal] } }),
  });
  const { user } = renderApp("/app/f/12/hesap-kurallari");

  await user.click(await screen.findByRole("button", { name: "Hesap kuralı ekle" }));
  const overtime = screen.getByLabelText("Fazla çalışma");
  expect(overtime).toHaveValue("1,75");
  expect(screen.getByLabelText("Günlük yemek tutarı (KDV hariç)")).toHaveValue("200");

  await user.clear(overtime);
  await user.type(overtime, "1.4");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("1,5 ya da 200 gibi yazın.")).toBeInTheDocument();
  expect(overtime).toHaveFocus();
  expect(server.sent(`PUT ${FIRM}/${thisMonth}`)).toHaveLength(0);

  await user.clear(overtime);
  await user.type(overtime, "1,4");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText(refusal)).toBeInTheDocument();
  expect(overtime).toHaveAccessibleDescription(expect.stringContaining(refusal));
});

test("yeni kural seçilen ayda geçerli değerlerle dolar, kişinin yazdığı kutu ezilmez", async () => {
  const [last, next, afterNext] = [-1, 1, 2].map((years) => String(Number(thisYear) + years)) as [string, string, string];
  serverWith({ [`GET ${FIRM}`]: { body: { applied: fromLaw, rehires: [], rules: [
    rule(`${next}-01-01`, [{ item: "Overtime", value: 3 }]),
    rule(`${last}-06-01`, [{ item: "Overtime", value: 2 }, { item: "HolidayWork", value: 2 }], { isCurrent: true }),
    rule(`${last}-01-01`, [{ item: "Overtime", value: 1.75 }]),
  ] } } });
  const { user } = renderApp("/app/f/12/hesap-kurallari");
  await user.click(await screen.findByRole("button", { name: "Hesap kuralı ekle" }));
  const overtime = screen.getByLabelText("Fazla çalışma");
  const choose = async (month: string, year: string) => {
    await user.selectOptions(screen.getByLabelText("Geçerli olduğu ilk ay"), month);
    await user.selectOptions(screen.getByLabelText("Yıl"), year);
  };

  expect(overtime).toHaveValue("2");
  await choose("Şubat", next);
  expect(overtime).toHaveValue("3");
  expect(screen.getByLabelText("Resmî tatilde çalışma")).toHaveValue("");
  await choose("Mart", last);
  expect(overtime).toHaveValue("1,75");

  await user.clear(overtime);
  await user.type(screen.getByLabelText("Günlük yemek tutarı (KDV hariç)"), "200");
  await choose("Şubat", next);
  expect(overtime).toHaveValue("");
  expect(screen.getByLabelText("Günlük yemek tutarı (KDV hariç)")).toHaveValue("200");
  expect(screen.queryByRole("option", { name: afterNext })).not.toBeInTheDocument();
});

test("yeniden işe alınanın yeni kuralı önceki dönemin değerleriyle dolmaz", async () => {
  serverWith({ [`GET ${PERSON}/hesap-kurallari`]: { body: { applied: fromLaw, rehires: [{ hiredOn: `${today().slice(0, 7)}-15`, termsFrom: thisMonth }], rules: [rule("2020-01-01", [{ item: "Overtime", value: 3 }])] } } });
  const { user } = renderApp("/app/f/12/personel/5?bolum=hesap-kurallari");
  const rules = await section("Kişinin hesap kuralları");
  await user.click(await rules.findByRole("button", { name: "Hesap kuralı ekle" }));
  const form = await section("Hesap kuralı ekle");
  await user.selectOptions(form.getByLabelText("Yıl"), String(Number(thisYear) + 1));

  expect(form.getByLabelText("Fazla çalışma")).toHaveValue("");
});

test("aynı anda gelen işlem yüzünden geri alınan okuma kendiliğinden yinelenir, yazma yinelenmez", async () => {
  const clash = problem(409, "Aynı anda başka bir işlem yapıldığı için tamamlanamadı. Yeniden deneyin.");
  let reads = 0;
  const server = serverWith({
    [`GET ${FIRM}`]: () => (++reads === 1 ? clash : { body: emptyRules }),
    [`PUT ${FIRM}/${thisYear}-01-01`]: clash,
  });
  const { user } = renderApp("/app/f/12/hesap-kurallari");

  await user.click(await screen.findByRole("button", { name: "Hesap kuralı ekle" }, { timeout: 3000 }));
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText(/Aynı anda başka bir işlem/)).toBeInTheDocument();
  expect(server.sent(`PUT ${FIRM}/${thisYear}-01-01`)).toHaveLength(1);
});

test("kural düzeltilir, başkası değiştirdiyse güncele dönülür, sorularak silinir", async () => {
  const stored = rule("2026-03-01", [{ item: "HolidayWork", value: 2 }], { isCurrent: true });
  const server = serverWith({
    [`GET ${FIRM}`]: { body: { applied: fromLaw, rules: [stored, rule("2026-01-01", [])], rehires: [] } },
    [`PUT ${FIRM}/2026-03-01`]: problem(409, "Bu ay için başka bir kural kayıtlı. Güncel kuralı açıp düzeltin.", { code: "record_changed" }),
    [`POST ${FIRM}/2026-03-01/sil`]: { status: 204 },
  });
  const { user } = renderApp("/app/f/12/hesap-kurallari");

  expect(await screen.findByText("Kendi değeri yok, yasal değerlere dönüldü.")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Düzelt: Mart 2026" }));
  expect(screen.getByLabelText("Geçerli olduğu ilk ay")).toHaveValue("Mart 2026");
  await user.clear(screen.getByLabelText("Resmî tatilde çalışma"));
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText(/başka bir kural kayıtlı/)).toBeInTheDocument();
  expect(server.sent(`PUT ${FIRM}/2026-03-01`)[0]!.body).toEqual({ version: stored.version, values: [] });

  await user.click(screen.getByRole("button", { name: "Güncel kurallara dön" }));
  await user.click(await screen.findByRole("button", { name: "Sil: Mart 2026" }));
  expect(server.sent(`POST ${FIRM}/2026-03-01/sil`)).toHaveLength(0);
  await user.click(screen.getByRole("button", { name: "Evet, sil" }));
  expect(await screen.findByText("Hesap kuralı silindi.")).toBeInTheDocument();
  expect(server.sent(`POST ${FIRM}/2026-03-01/sil`)[0]!.body).toEqual({ version: stored.version });
});

test("kişinin kuralı kendi adresine yazılır, boş kalem firmaya döner", async () => {
  const server = serverWith({
    [`GET ${PERSON}/hesap-kurallari`]: { body: { applied: [{ item: "Overtime", value: 2, source: "Company" }, { item: "HolidayWork", value: 2, source: "Employee" }], rules: [], rehires: [] } },
    [`PUT ${PERSON}/hesap-kurallari/2027-06-01`]: { status: 204 },
  });
  const { user } = renderApp("/app/f/12/personel/5?bolum=hesap-kurallari");

  const rules = await section("Kişinin hesap kuralları");
  expect(await rules.findByRole("row", { name: /^Fazla çalışma Saat ücreti × 2 Firma kuralı/ })).toBeInTheDocument();
  expect(rules.getByRole("row", { name: /^Resmî tatilde çalışma Günlük ücret × 2 Kişi kuralı/ })).toBeInTheDocument();

  await user.click(rules.getByRole("button", { name: "Hesap kuralı ekle" }));
  const form = await section("Hesap kuralı ekle");
  expect(form.getByText(/Boş bıraktığınız kalem firmanın değerlerine döner/)).toBeInTheDocument();
  await user.selectOptions(form.getByLabelText("Geçerli olduğu ilk ay"), "Haziran");
  await user.selectOptions(form.getByLabelText("Yıl"), "2027");
  await user.type(form.getByLabelText("Aylık çalışma saati"), "187,5");
  await user.click(form.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByText("Hesap kuralı kaydedildi.")).toBeInTheDocument();
  expect(server.sent(`PUT ${PERSON}/hesap-kurallari/2027-06-01`)[0]!.body).toEqual({ version: null, values: [{ item: "MonthlyHours", value: "187.5" }] });
});

test("ücret tarihli yazılır; tutar okunamazsa ya da net brüt seçilmezse gönderilmez", async () => {
  let current: Wage[] = [];
  const address = `${PERSON}/ucretler/${thisYear}-01-01`;
  const server = serverWith({
    [`GET ${PERSON}/ucretler`]: () => ({ body: { rehires: [], wages: current } }),
    [`PUT ${address}`]: () => {
      current = [wage(`${thisYear}-01-01`, { isCurrent: true })];
      return { status: 204 };
    },
  });
  const { user } = renderApp("/app/f/12/personel/5?bolum=ucret");

  const wages = await section("Ücret");
  expect(await wages.findByText(/Henüz ücret girilmedi/)).toBeInTheDocument();
  await user.click(wages.getByRole("button", { name: "Ücret ekle" }));
  const form = await section("Ücret ekle");
  await user.type(form.getByLabelText("Aylık ücret (TL)"), "45.00");
  await user.click(form.getByRole("button", { name: "Kaydet" }));
  expect(await form.findByText("Tutarı 45.000 ya da 45.000,50 gibi yazın.")).toBeInTheDocument();
  expect(form.getByText("Net mi brüt mü, seçin.")).toBeInTheDocument();
  expect(server.sent(`PUT ${address}`)).toHaveLength(0);

  await user.type(form.getByLabelText("Aylık ücret (TL)"), "0");
  await user.selectOptions(form.getByLabelText("Net mi, brüt mü"), "Net");
  await user.click(form.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Aylık 45.000,00 TL, net")).toBeInTheDocument();
  expect(server.sent(`PUT ${address}`)[0]!.body).toEqual({ version: null, amount: "45000", basis: "Net" });
});

test("zamda net brüt seçimi önceki ücretten gelir; okunamayan ücret yeniden yazılır, sorularak silinir", async () => {
  const unreadable = wage("2026-02-01", { amount: null, isCurrent: true });
  const server = serverWith({
    [`GET ${PERSON}/ucretler`]: { body: { rehires: [], wages: [unreadable, wage("2025-01-01", { basis: "Gross" })] } },
    [`PUT ${PERSON}/ucretler/2026-02-01`]: { status: 204 },
    [`POST ${PERSON}/ucretler/2025-01-01/sil`]: { status: 204 },
  });
  const { user } = renderApp("/app/f/12/personel/5?bolum=ucret");

  expect(await screen.findByText(/Kayıt okunamıyor/)).toBeInTheDocument();
  expect(screen.getByText("Aylık 45.000,00 TL, brüt")).toBeInTheDocument();
  await user.click((await section("Ücret")).getByRole("button", { name: "Ücret ekle" }));
  expect(screen.getByLabelText("Net mi, brüt mü")).toHaveValue("Net");
  expect(screen.getByLabelText("Aylık ücret (TL)")).toHaveValue("");
  await user.click(screen.getByRole("button", { name: "Vazgeç" }));

  await user.click(await screen.findByRole("button", { name: "Düzelt: Şubat 2026" }));
  await user.type(screen.getByLabelText("Aylık ücret (TL)"), "50.000");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Ücret kaydedildi.")).toBeInTheDocument();
  expect(server.sent(`PUT ${PERSON}/ucretler/2026-02-01`)[0]!.body).toEqual({ version: unreadable.version, amount: "50000", basis: "Net" });

  await user.click(screen.getByRole("button", { name: "Sil: Ocak 2025" }));
  await user.click(screen.getByRole("button", { name: "Evet, sil" }));
  expect(await screen.findByText("Ücret silindi.")).toBeInTheDocument();
});

const openMonth = (...periods: Partial<PeriodPay>[]) => {
  serverWith({
    [`GET ${PERSON}/puantaj?year=2026&month=11`]: { body: {
      employeeId: 5, firstName: "Ayşe", lastName: "Yılmaz", days: [{ date: "2026-11-01", kind: "WeeklyRest", holiday: null, leave: null, reason: null, workedMinutes: 0 }],
      issues: [], entries: [], leaves: [], totals: { missingByReason: [] }, closing: null, isLeftOut: false,
    } },
    [`GET ${PERSON}/puantaj/hesap?year=2026&month=11`]: { body: { periods: periods.map((period) => ({ hiredOn: "2025-01-06", leftOn: null, ...period })) } },
    "GET /firmalar/12/eksik-gun-nedenleri": { body: [] },
    "GET /firmalar/12/izin-turleri": { body: [] },
  });
  return renderApp("/app/f/12/puantaj/5?ay=2026-11");
};

test("puantaj kalemi, miktarı, oranı, kaynağı ve tutarı gösterir; bordro olmadığını söyler", async () => {
  openMonth({
    wage: { amount: 45_000, basis: "Net" }, monthlyHours: { item: "MonthlyHours", value: 200, source: "Employee" },
    lines: [
      { rate: { item: "Overtime", value: 2, source: "Company" }, quantity: 2.5, amount: 1_125 },
      { rate: { item: "HolidayWork", value: 1, source: "Law" }, quantity: 1, amount: 1_500 },
    ],
    total: 2_625, notices: ["RestWorkBeyondDay", "MonthlyHoursBelowSchedule"],
  });

  const pay = await section("Ek kazançlar");
  expect(pay.getByText(/Bu bir bordro değildir.*vergi, prim ve kesinti içermez/)).toBeInTheDocument();
  expect(await pay.findByRole("row", { name: "Fazla çalışma 2,5 saat Saat ücreti × 2 Firma kuralı 1.125,00 TL" })).toBeInTheDocument();
  expect(pay.getByRole("row", { name: "Resmî tatilde çalışma 1 gün Günlük ücret × 1 Yasal değer 1.500,00 TL" })).toBeInTheDocument();
  expect(pay.getByRole("row", { name: "Toplam 2.625,00 TL" })).toBeInTheDocument();
  expect(pay.getByText("Aylık ücret 45.000,00 TL (net). Saat ücreti, aylık ücret 200 saate bölünerek bulundu (kişi kuralı). Ücret net olduğu için tutarlar da nettir.")).toBeInTheDocument();
  expect(pay.getByText(/günlük çalışma süresi aşılmış/)).toBeInTheDocument();
  expect(pay.getByText(/aylık saat, haftalık çalışma düzenine göre çok küçük/)).toBeInTheDocument();
});

test("ücret yoksa tutar uydurulmaz, kişinin sayfasına yönlendirilir", async () => {
  openMonth({
    wage: null, monthlyHours: { item: "MonthlyHours", value: 225, source: "Law" },
    lines: [{ rate: { item: "Overtime", value: 1.5, source: "Law" }, quantity: 1, amount: null }], total: null, notices: ["WageMissing"],
  });

  const pay = await section("Ek kazançlar");
  expect(await pay.findByRole("row", { name: "Fazla çalışma 1 saat Saat ücreti × 1,5 Yasal değer Hesaplanamadı" })).toBeInTheDocument();
  expect(pay.getByRole("row", { name: "Toplam Hesaplanamadı" })).toBeInTheDocument();
  expect(pay.getByText(/geçerli bir ücret girilmemiş/)).toBeInTheDocument();
  expect(pay.getByRole("link", { name: "Kişinin sayfasını aç" })).toHaveAttribute("href", "/app/f/12/personel/5?bolum=ucret");
});

test("ek kazancı olmayan ay boş tablo göstermez", async () => {
  openMonth({ wage: null, monthlyHours: null, lines: [], total: 0, notices: [] });

  expect(await screen.findByText("Bu ay ücrete eklenecek çalışma yok.")).toBeInTheDocument();
  expect(Object.keys(payItems)).toEqual(items.map(({ item }) => item));
});

test("sigorta ve vergi durumu yazılır, sonraki ay öncekinin değerleriyle açılır ve yalnız yazılanlar görünür", async () => {
  const STATUS = `${PERSON}/sigorta-durumu`;
  let list: PayrollStatus[] = [];
  const server = serverWith({
    [`GET ${STATUS}`]: () => ({ body: { rehires: [], statuses: list } }),
    [`PUT ${STATUS}/${thisYear}-01-01`]: () => {
      list = [{ effectiveFrom: `${thisYear}-01-01`, version: "d1", isCurrent: true, values: { insurance: "FullCoverage", incentive: "05510", disability: null, appliesMinimumWageExemption: false } }];
      return { status: 204 };
    },
    [`PUT ${STATUS}/${thisMonth}`]: problem(400, "Doğrulama hatası.", { errors: { "Values.Incentive": ["Kanun numarası SGK'nın teşvik listesinden seçilmeli."] } }),
  });
  const { user } = renderApp("/app/f/12/personel/5?bolum=sigorta-vergi");
  await user.click(await (await section("Sigorta ve vergi durumu")).findByRole("button", { name: "Durum ekle" }));
  let form = await section("Durum ekle");
  expect(form.queryByRole("option", { name: "Uygulanıyor", selected: true })).toBeNull();
  await user.selectOptions(form.getByLabelText("Sigorta durumu"), "Tüm sigorta kolları");
  await user.selectOptions(form.getByLabelText("Teşvik kanun no"), "05510 - Puan indirimi");
  expect(form.getByLabelText("Asgari ücret istisnası")).toHaveAccessibleDescription(/yalnız burada çalışıyorsa "Uygulanıyor" seçin.*başka işyerinde kullanan kişi içindir/);
  await user.selectOptions(form.getByLabelText("Asgari ücret istisnası"), "Uygulanmıyor");
  await user.click(form.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByText("Durum kaydedildi.")).toBeInTheDocument();
  expect(server.sent(`PUT ${STATUS}/${thisYear}-01-01`)[0]!.body).toEqual({
    version: null, values: { insurance: "FullCoverage", incentive: "05510", disability: null, appliesMinimumWageExemption: false },
  });
  expect(screen.getByText("Sigorta durumu: Tüm sigorta kolları. Teşvik kanun no: 05510 - Puan indirimi. Asgari ücret istisnası: Uygulanmıyor")).toBeInTheDocument();

  await user.click(screen.getByRole("button", { name: "Durum ekle" }));
  form = await section("Durum ekle");
  expect(form.getByLabelText("Teşvik kanun no")).toHaveValue("05510");
  expect(form.getByLabelText("Asgari ücret istisnası")).toHaveValue("false");
  await user.click(form.getByRole("button", { name: "Kaydet" }));
  expect(await form.findByText("Kanun numarası SGK'nın teşvik listesinden seçilmeli.")).toBeInTheDocument();
  expect(form.getByLabelText("Teşvik kanun no")).toHaveFocus();
});

test("okunamayan durum söylenir, okunan sürümle yeniden yazılır ve sorularak silinir", async () => {
  const STATUS = `${PERSON}/sigorta-durumu`;
  const unreadable: PayrollStatus = { effectiveFrom: "2026-02-01", version: "d2", isCurrent: true, values: null };
  const server = serverWith({
    [`GET ${STATUS}`]: { body: { rehires: [], statuses: [unreadable] } },
    [`PUT ${STATUS}/2026-02-01`]: { status: 204 },
    [`POST ${STATUS}/2026-02-01/sil`]: { status: 204 },
  });
  const { user } = renderApp("/app/f/12/personel/5?bolum=sigorta-vergi");
  const list = await section("Sigorta ve vergi durumu");
  expect(await list.findByText("Kayıt okunamıyor. Düzelt'e basıp yeniden yazın.")).toBeInTheDocument();
  await user.click(list.getByRole("button", { name: "Düzelt: Şubat 2026" }));
  const form = await section("Durumu düzelt");
  await user.selectOptions(form.getByLabelText("Engellilik derecesi"), "2. derece");
  await user.click(form.getByRole("button", { name: "Kaydet" }));

  await screen.findByText("Durum kaydedildi.");
  expect(server.sent(`PUT ${STATUS}/2026-02-01`)[0]!.body).toEqual({
    version: "d2", values: { insurance: null, incentive: null, disability: "Second", appliesMinimumWageExemption: null },
  });
  await user.click((await section("Sigorta ve vergi durumu")).getByRole("button", { name: "Sil: Şubat 2026" }));
  await user.click(screen.getByRole("button", { name: "Evet, sil" }));
  await screen.findByText("Durum silindi.");
  expect(server.sent(`POST ${STATUS}/2026-02-01/sil`)[0]!.body).toEqual({ version: "d2" });
});

describe("aynı ayda çıkıp yeniden giren kişi", () => {
  const STATUS = `${PERSON}/sigorta-durumu`;
  const nextYear = String(Number(thisYear) + 1);
  const entry = `${nextYear}-06-11`;
  const status = (effectiveFrom: string, incentive: string): PayrollStatus => ({
    effectiveFrom, version: `d-${effectiveFrom}`, isCurrent: false,
    values: { insurance: "FullCoverage", incentive, disability: null, appliesMinimumWageExemption: null },
  });
  const body: PayrollStatuses = {
    rehires: [{ hiredOn: entry, termsFrom: entry }],
    statuses: [status(`${nextYear}-08-01`, "00000"), status(`${thisYear}-01-01`, "05510")],
  };

  test("durum formu yeni dönemin giriş gününü önerir ve eski dönemin değerleriyle dolmaz", async () => {
    const server = serverWith({ [`GET ${STATUS}`]: { body }, [`PUT ${STATUS}/${entry}`]: { status: 204 } });
    const { user } = renderApp("/app/f/12/personel/5?bolum=sigorta-vergi");
    await user.click(await (await section("Sigorta ve vergi durumu")).findByRole("button", { name: "Durum ekle" }));
    const form = await section("Durum ekle");

    expect(form.getByLabelText("Geçerli olduğu ilk ay")).toHaveDisplayValue("Haziran");
    expect(form.getByLabelText("Çalışma dönemi")).toHaveDisplayValue(`11 Haziran ${nextYear} girişli dönem`);
    expect(form.getByLabelText("Teşvik kanun no")).toHaveValue("");
    await user.selectOptions(form.getByLabelText("Sigorta durumu"), "Emekli (sosyal güvenlik destek primi)");
    await user.click(form.getByRole("button", { name: "Kaydet" }));

    await screen.findByText("Durum kaydedildi.");
    expect(server.sent(`PUT ${STATUS}/${entry}`)[0]!.body).toMatchObject({ values: { insurance: "SupportPremium", incentive: null } });
  });

  test("form seçilen dönemin ve ayın değerlerini izler, kişinin seçtiğini değiştirmez", async () => {
    const server = serverWith({ [`GET ${STATUS}`]: { body }, [`PUT ${STATUS}/${nextYear}-06-01`]: { status: 204 } });
    const { user } = renderApp("/app/f/12/personel/5?bolum=sigorta-vergi");
    await user.click(await (await section("Sigorta ve vergi durumu")).findByRole("button", { name: "Durum ekle" }));
    const form = await section("Durum ekle");
    const incentive = form.getByLabelText("Teşvik kanun no");
    const month = form.getByLabelText("Geçerli olduğu ilk ay");

    await user.selectOptions(form.getByLabelText("Engellilik derecesi"), "2. derece");
    await user.selectOptions(form.getByLabelText("Çalışma dönemi"), "Ay başında süren dönem");
    expect(incentive).toHaveValue("05510");
    await user.selectOptions(month, "Mayıs");
    expect(incentive).toHaveValue("05510");
    expect(form.queryByLabelText("Çalışma dönemi")).toBeNull();
    await user.selectOptions(month, "Temmuz");
    expect(incentive).toHaveValue("");
    await user.selectOptions(month, "Eylül");
    expect(incentive).toHaveValue("00000");
    await user.selectOptions(month, "Haziran");
    expect(form.getByLabelText("Çalışma dönemi")).toHaveValue(entry);
    await user.selectOptions(form.getByLabelText("Çalışma dönemi"), "Ay başında süren dönem");
    await user.click(form.getByRole("button", { name: "Kaydet" }));

    await screen.findByText("Durum kaydedildi.");
    expect(server.sent(`PUT ${STATUS}/${nextYear}-06-01`)[0]!.body).toEqual({
      version: null, values: { insurance: "FullCoverage", incentive: "05510", disability: "Second", appliesMinimumWageExemption: null },
    });
  });

  test("giriş gününden başlayan kayıt listede ve düzeltmede günüyle yazar", async () => {
    serverWith({ [`GET ${STATUS}`]: { body: { ...body, statuses: [status(entry, "05510")] } } });
    const { user } = renderApp("/app/f/12/personel/5?bolum=sigorta-vergi");
    const list = await section("Sigorta ve vergi durumu");

    expect(await list.findByRole("heading", { name: `11 Haziran ${nextYear} gününden itibaren` })).toBeInTheDocument();
    await user.click(list.getByRole("button", { name: `Düzelt: 11 Haziran ${nextYear}` }));
    const form = await section("Durumu düzelt");
    expect(form.getByLabelText("Geçerli olduğu ilk gün")).toHaveValue(`11 Haziran ${nextYear}`);
    expect(form.queryByLabelText("Çalışma dönemi")).toBeNull();
  });

  test("ücret ve kişi kuralı da dönem dönem yazılır, eski dönemin değerleriyle dolmaz", async () => {
    const { rehires } = body;
    const server = serverWith({
      [`GET ${PERSON}/ucretler`]: { body: { rehires, wages: [wage(`${thisYear}-01-01`)] } },
      [`GET ${PERSON}/hesap-kurallari`]: { body: { ...emptyRules, rehires, rules: [rule(`${thisYear}-01-01`, [{ item: "Overtime", value: 3 }])] } },
      [`PUT ${PERSON}/ucretler/${entry}`]: { status: 204 },
      [`PUT ${PERSON}/hesap-kurallari/${nextYear}-06-01`]: { status: 204 },
    });
    const { user } = renderApp("/app/f/12/personel/5?bolum=ucret");

    await user.click(await (await section("Ücret")).findByRole("button", { name: "Ücret ekle" }));
    let form = await section("Ücret ekle");
    expect(form.getByLabelText("Çalışma dönemi")).toHaveDisplayValue(`11 Haziran ${nextYear} girişli dönem`);
    await user.type(form.getByLabelText("Aylık ücret (TL)"), "60.000");
    await user.click(form.getByRole("button", { name: "Kaydet" }));
    await screen.findByText("Ücret kaydedildi.");
    expect(server.sent(`PUT ${PERSON}/ucretler/${entry}`)[0]!.body).toEqual({ version: null, amount: "60000", basis: "Net" });

    await user.click(screen.getByRole("link", { name: /^Hesap kuralları (Firmayla aynı|Kişiye özel)/ }));
    await user.click(await (await section("Kişinin hesap kuralları")).findByRole("button", { name: "Hesap kuralı ekle" }));
    form = await section("Hesap kuralı ekle");
    expect(form.getByLabelText("Fazla çalışma")).toHaveValue("");
    await user.selectOptions(form.getByLabelText("Çalışma dönemi"), "Ay başında süren dönem");
    expect(form.getByLabelText("Fazla çalışma")).toHaveValue("3");
    await user.click(form.getByRole("button", { name: "Kaydet" }));
    await screen.findByText("Hesap kuralı kaydedildi.");
    expect(server.sent(`PUT ${PERSON}/hesap-kurallari/${nextYear}-06-01`)).toHaveLength(1);
  });

  test("ay içindeki iki dönemin ek kazancı ayrı ayrı görünür", async () => {
    openMonth({ leftOn: "2026-11-10", lines: [], total: 0, notices: [] }, {
      hiredOn: "2026-11-16", wage: { amount: 60_000, basis: "Net" }, monthlyHours: null,
      lines: [{ rate: { item: "HolidayWork", value: 1, source: "Law" }, quantity: 1, amount: 2_000 }], total: 2_000, notices: ["EmployeeRuleLapsed"],
    });

    const pay = await section("Ek kazançlar");
    expect(await pay.findByRole("heading", { name: "6 Ocak 2025 girişli dönem, 10 Kasım 2026 çıkışlı" })).toBeInTheDocument();
    expect(pay.getByRole("heading", { name: "16 Kasım 2026 girişli dönem" })).toBeInTheDocument();
    expect(pay.getAllByRole("table")).toHaveLength(1);
    expect(pay.getByText(/önceki çalışma döneminde yazılmış hesap kuralı/)).toBeInTheDocument();
  });
});
