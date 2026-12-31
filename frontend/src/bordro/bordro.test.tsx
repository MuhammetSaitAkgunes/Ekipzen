import { screen, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import type { Payslip, PayrollMonth, PayrollPerson, PayrollPersonDetail } from "../api/payroll";
import { startSession } from "../api/session";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { saveFile } from "../ui/saveFile";

vi.mock("../ui/saveFile");

const MONTH = "/firmalar/12/bordro/2026-11-01";
const PERSON = `${MONTH}/personel/5`;
const SETTINGS = "/firmalar/12/bordro-ayarlari";

const ayse: PayrollPerson = {
  employeeId: 5, firstName: "Ayşe", lastName: "Yılmaz", hiredOn: "2025-01-06", grossPay: 45_000, netPay: 37_000.5, amountPayable: 36_000.5,
  refusals: [], notices: [], warnings: [], comparison: "Matches", differences: 0,
};
const burak: PayrollPerson = {
  ...ayse, employeeId: 6, firstName: "Burak", grossPay: null, netPay: null, amountPayable: null, refusals: ["Ücret girilmemiş."], comparison: "NotCalculated",
};
const settings = { effectiveFrom: "2026-01-01", version: "a1", mealPayment: "Card", employerDiscount: "General" } as const;
const draft: PayrollMonth = {
  state: "Draft", unsupportedMonth: null, settings, fingerprint: "ozet-1", hasOpenItems: true, hasLostBasis: false, people: [ayse, burak], history: [],
};
const approval = { id: 9, approvedAtUtc: "2026-12-03T07:30:00Z", approvedBy: "Mehmet Can", isInForce: true, withdrawal: null };
const approved: PayrollMonth = { ...draft, state: "Approved", fingerprint: null, history: [approval] };

const payslip: Payslip = {
  hiredOn: "2025-01-06", leftOn: null, refusals: [], notices: [], warnings: [], basis: "Gross", taxBasesFrom: "EarlierPayroll", appliesMinimumWageExemption: true,
  amounts: {
    premiumDays: 30, workedDays: 21, earnings: [{ kind: "Wage", amount: 45_000 }, { kind: "Bonus", amount: 1_000 }], grossPay: 46_000, premiumExemptMeal: 0,
    premiumBase: 46_000, employeePremium: 6_440, employeeUnemployment: 460, taxExemptMeal: 0, disabilityDeduction: 0, taxBase: 39_100, cumulativeTaxBase: 421_600,
    calculatedIncomeTax: 10_557, incomeTaxExemption: 5_615.1, incomeTax: 4_941.9, stampTaxExemption: 250.7, stampTax: 98.44, netPay: 34_059.66,
    garnishmentTotal: 0, otherDeductions: 750, amountPayable: 33_309.66, employerPremium: 9_085, employerPremiumDiscount: 920, employerUnemployment: 920, employerCost: 56_005,
  },
  garnishments: [],
  comparison: [
    { line: "GrossPay", calculated: 46_000, external: 46_000, differs: false }, { line: "NetPay", calculated: 34_059.66, external: 34_060, differs: true },
    { line: "StampTax", calculated: 98.44, external: null, differs: false },
  ],
};
const noEntry = { bonus: 0, transportAllowance: 0, otherEarnings: 0, otherDeductions: 0, taxBaseBefore: null, minimumWageTaxBaseBefore: null, taxBasesFromStatement: false, paidDebts: [] };
const detail: PayrollPersonDetail = {
  employeeId: 5, firstName: "Ayşe", lastName: "Yılmaz", state: "Draft", payslips: [payslip], entry: { version: null, values: noEntry },
  external: { version: "d1", amounts: [{ line: "GrossPay", amount: 46_000 }, { line: "NetPay", amount: 34_060 }] }, debts: [],
};

const serverWith = (handlers: Parameters<typeof fakeServer>[0] = {}, role = "Advisor") => fakeServer({
  "GET /firmalar": { body: [{ id: 12, name: "Defne A.Ş.", role, available: true }] },
  "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role } },
  [`GET ${MONTH}`]: { body: draft },
  [`GET ${PERSON}`]: { body: detail },
  [`GET ${SETTINGS}`]: { body: [settings] },
  ...handlers,
});

const region = async (name: string) => within(await screen.findByRole("region", { name }));
const PAGE = "/app/f/12/bordro?ay=2026-11";
const PERSON_PAGE = "/app/f/12/bordro/5?ay=2026-11";

beforeEach(() => startSession(sessionOf(person("mehmet"))));

test("ayın bordrosu kişileri, hesaplanamayanın nedenini ve kontrol amaçlı olduğunu gösterir", async () => {
  serverWith();
  renderApp(PAGE);

  expect(await screen.findByRole("row", { name: /^Ayşe Yılmaz 45\.000,00 TL 37\.000,50 TL 36\.000,50 TL Tutuyor/ })).toBeInTheDocument();
  expect(screen.getByRole("row", { name: /^Burak Yılmaz Ücret girilmemiş\. Yok Yok Yok Hesaplanamadı/ })).toBeInTheDocument();
  expect(screen.getByText(/resmî bordro değildir/)).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Ayşe Yılmaz" })).toHaveAttribute("href", PERSON_PAGE);
  expect(screen.getByText("Yemek yardımı: Yemek kartı ya da çeki. İşveren indirimi: Genel indirim.")).toBeInTheDocument();
});

test("kapanmamış ayda bordro yerine ay kapanışına yol gösterilir", async () => {
  serverWith({ [`GET ${MONTH}`]: { body: { ...draft, state: "MonthOpen", people: [], fingerprint: null } } });
  renderApp(PAGE);

  expect(await screen.findByText("Kasım 2026 kapalı değil")).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Ay kapanışını aç" })).toHaveAttribute("href", expect.stringContaining("?ay=2026-11"));
  expect(screen.queryByRole("region", { name: "Müşavir onayı" })).toBeNull();
});

test("müşavir açık kalemleri gördüğünü işaretlemeden onaylayamaz; onay görülen bordroya verilir", async () => {
  let current = draft;
  const server = serverWith({
    [`GET ${MONTH}`]: () => ({ body: current }),
    [`POST ${MONTH}/onayla`]: () => { current = approved; return { status: 204 }; },
  });
  const { user } = renderApp(PAGE);

  await user.click(await screen.findByRole("button", { name: "Bordroyu onayla" }));
  expect(screen.getByText(/Hesaplanan 1 kişi/)).toBeInTheDocument();
  const confirm = screen.getByRole("button", { name: "Onaylıyorum" });
  expect(confirm).toBeDisabled();
  await user.click(screen.getByRole("checkbox"));
  await user.click(confirm);

  expect(await screen.findByText("Kasım 2026 bordrosu onaylandı.")).toBeInTheDocument();
  expect(server.sent(`POST ${MONTH}/onayla`)[0]!.body).toEqual({ requestId: expect.any(String), fingerprint: "ozet-1", acceptsOpenItems: true });
  expect(screen.getByText("Mehmet Can onayladı").closest("li")).toHaveTextContent(/3 Aralık 2026/);
  expect(screen.queryByRole("region", { name: "Müşavirin programıyla karşılaştır" })).toBeNull();
});

test("onay sırasında bordro değişirse güncel bordro için yeniden onay istenir", async () => {
  let current = draft;
  serverWith({
    [`GET ${MONTH}`]: () => ({ body: current }),
    [`POST ${MONTH}/onayla`]: () => { current = { ...draft, fingerprint: "ozet-2" }; return problem(409, "Bordro onaylanmadı: siz bakarken değişti.", { code: "record_changed" }); },
  });
  const { user } = renderApp(PAGE);
  await user.click(await screen.findByRole("button", { name: "Bordroyu onayla" }));
  await user.click(screen.getByRole("checkbox"));
  await user.click(screen.getByRole("button", { name: "Onaylıyorum" }));

  expect(await screen.findByText(/siz bakarken değişti/)).toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Bordroyu onayla" })).toBeInTheDocument();
  expect(screen.queryByRole("checkbox")).toBeNull();
});

test("eskimiş matrah taslakta kişisiyle söylenir, prim devri bilinmiyorsa o da", async () => {
  serverWith({ [`GET ${MONTH}`]: { body: { ...draft, hasLostBasis: true, people: [{ ...ayse, notices: ["BasesOutdated", "PremiumCarryUnknown"] }] } } });
  const { user } = renderApp(PAGE);

  expect(await screen.findByText(/bu ay kendiliğinden yeniden hesaplanır/)).toBeInTheDocument();
  expect(screen.getByText(/Kesilen vergi ya da icra yanlış olabilir/)).toBeInTheDocument();
  expect(screen.getByText(/aşan kısım bu ayın primine de girer/)).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Bordroyu onayla" }));
  expect(screen.getByRole("checkbox", { name: /eski haline dayanan kişileri gördüm/ })).not.toBeChecked();
});

test("firma yetkilisi onay düğmesi görmez, müşavir onayını gerekçeyle geri alır", async () => {
  serverWith({}, "CompanyAdmin");
  const view = renderApp(PAGE);
  expect(await screen.findByText(/yalnız mali müşavir onaylayabilir/)).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Bordroyu onayla" })).toBeNull();
  view.unmount();

  const server = serverWith({ [`GET ${MONTH}`]: { body: { ...approved, hasLostBasis: true } }, [`POST ${MONTH}/onayi-geri-al`]: { status: 204 } });
  const { user } = renderApp(PAGE);
  expect(await screen.findByText(/sonra bu ayın onayını geri alıp yeniden onaylayın/)).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Onayı geri al" }));
  await user.type(screen.getByLabelText("Neden geri alınıyor?"), "Avans eklenecek");
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Geri al" }));
  expect(await screen.findByText("Onay geri alındı.")).toBeInTheDocument();
  expect(server.sent(`POST ${MONTH}/onayi-geri-al`)[0]!.body).toEqual({ payrollId: 9, reason: "Avans eklenecek" });
});

test("şablon iner, yüklenen dosyanın yazılmayan satırları nedenleriyle görünür", async () => {
  const server = serverWith({
    [`GET ${MONTH}/dokum-sablonu`]: { body: new Blob(["x"]) },
    [`POST ${MONTH}/dokum`]: { body: { saved: 3, problems: [{ row: 7, message: "Bu kişi kapatılan ayda yok." }], warnings: [{ row: 9, message: "Ad farklı." }], taxBases: [], monthStated: true } },
  });
  const { user } = renderApp(PAGE);
  const file = await region("Müşavirin programıyla karşılaştır");
  await user.click(file.getByRole("button", { name: "Şablonu indir" }));
  expect(saveFile).toHaveBeenCalledWith(expect.anything(), "bordro-karsilastirma-2026-11.xlsx");

  await user.upload(file.getByLabelText("Bordro dökümü ya da doldurulmuş şablon"), new File(["x"], "dokum.xlsx"));
  await user.click(file.getByRole("button", { name: "Yükle ve karşılaştır" }));
  expect(await file.findByText("3 kişinin tutarları yazıldı.")).toBeInTheDocument();
  expect(within(file.getByRole("region", { name: "Denetlenecek satırlar" })).getByText("9. satır: Ad farklı.")).toBeInTheDocument();
  expect(file.getByText("7. satır: Bu kişi kapatılan ayda yok.")).toBeInTheDocument();
  expect((server.sent(`POST ${MONTH}/dokum`)[0]!.body as FormData).get("file")).toBeInstanceOf(File);
  expect(file.queryByRole("region", { name: "Önceki ayların vergi matrahı" })).toBeNull();
  expect(file.queryByText(/hangi ayın olduğu okunamadı/)).toBeNull();
});

test("dosyadan dolan ve dolmayan matrahlar nedeniyle listelenir, kişinin işi olanlar öndedir", async () => {
  const filled = { employeeId: 5, firstName: "Ayşe", lastName: "Yılmaz", result: "Filled", taxBase: 382_500, minimumWageTaxBase: 280_755, months: 10, current: null, doubt: null };
  const taxBases = [
    filled,
    { ...filled, employeeId: 6, firstName: "Burak", result: "NeedsEntry", taxBase: 33_150, minimumWageTaxBase: 28_075.5, months: 1, doubt: "IncomeTaxDiffers" },
    { ...filled, employeeId: 7, firstName: "Ceren", result: "DiffersFromEntered", current: 380_000 },
    { ...filled, employeeId: 8, firstName: "Deniz", result: "DiffersFromPayroll", current: 381_000 },
    { ...filled, employeeId: 9, firstName: "Elif", result: "Removed", doubt: "SeveralRows" },
  ];
  serverWith({ [`POST ${MONTH}/dokum`]: { body: { saved: 5, problems: [], warnings: [], taxBases, monthStated: false } } });
  const { user } = renderApp(PAGE);
  await user.upload(await screen.findByLabelText("Bordro dökümü ya da doldurulmuş şablon"), new File(["x"], "dokum.xlsx"));
  await user.click(screen.getByRole("button", { name: "Yükle ve karşılaştır" }));

  expect(await screen.findByText(/hangi ayın olduğu okunamadı/)).toBeInTheDocument();
  const list = await region("Önceki ayların vergi matrahı");
  expect(list.getByText(/^1 kişinin önceki aylardan birikmiş matrahı.*ay sayısını denetleyin/)).toBeInTheDocument();
  expect(list.getByText(/^4 kişininki yazılmadı/)).toBeInTheDocument();
  const rows = list.getAllByRole("row").slice(1).map((row) => row.textContent);
  expect(rows).toEqual([
    expect.stringMatching(/^Burak Yılmaz33\.150,00 TLYazılmadı1 ayın hepsinde uygulandıysa 28\.075,50 TLSiz yazın.*gelir vergisi bu tutarla çıkmıyor/),
    expect.stringMatching(/^Ceren Yılmaz382\.500,00 TLYazılmadıFark varElle yazılmış matrah 380\.000,00 TL\. Değiştirilmedi\.$/),
    expect.stringMatching(/^Deniz Yılmaz.*Önceki ayın onaylı bordrosundaki matrah 381\.000,00 TL/),
    expect.stringMatching(/^Elif Yılmaz.*Siz yazın.*birden çok satırı var.*Önceki dosyadan dolan matrah silindi\.$/),
    "Ayşe Yılmaz382.500,00 TL280.755,00 TL10 ayDolduruldu",
  ]);
  expect(list.getByRole("link", { name: "Burak Yılmaz" })).toHaveAttribute("href", "/app/f/12/bordro/6?ay=2026-11");
});

test("dosyadan dolan matrahın nereden geldiği kişinin sayfasında yazar; birleşik işveren payı ve eksik kalemler adıyla görünür", async () => {
  const values = { ...noEntry, taxBaseBefore: 382_500, minimumWageTaxBaseBefore: 280_755, taxBasesFromStatement: true };
  const comparison: Payslip["comparison"] = [
    { line: "StampTax", calculated: 98.44, external: null, differs: false }, { line: "EmployerPremium", calculated: 9_085, external: null, differs: false },
    { line: "EmployerUnemployment", calculated: 920, external: null, differs: false },
    { line: "EmployerPremiumAndUnemployment", calculated: 10_005, external: 10_005.01, differs: false },
  ];
  serverWith({ [`GET ${PERSON}`]: { body: { ...detail, entry: { version: "e1", values }, payslips: [{ ...payslip, taxBasesFrom: "ExternalStatement", comparison }] } } });
  renderApp(PERSON_PAGE);

  expect((await region("Hesap")).getByText(/Önceki vergi matrahı müşavirin dosyasından, istisna matrahı Ekipzen'in hesabından/)).toBeInTheDocument();
  expect((await region("Ayın girdileri")).getByText(/İki matrahı siz yazmadınız/)).toBeInTheDocument();
  const external = await region("Müşavirin programındaki bordro");
  expect(external.getByRole("row", { name: "SGK ve işsizlik işveren payı 10.005,00 TL 10.005,01 TL Tutuyor" })).toBeInTheDocument();
  expect(external.getByText("Müşavirin dosyasında olmadığı için karşılaştırılmayan: Kesilen damga vergisi.")).toBeInTheDocument();
});

test("kişinin hesabı satır satır, karşılaştırması farkıyla görünür", async () => {
  serverWith();
  renderApp(PERSON_PAGE);

  const account = await region("Hesap");
  expect(account.getByRole("row", { name: "İkramiye ve prim 1.000,00 TL" })).toBeInTheDocument();
  expect(account.getByRole("row", { name: "Net ödenen 33.309,66 TL" })).toBeInTheDocument();
  expect(account.queryByText("Engellilik indirimi")).toBeNull();
  expect(account.getByText(/önceki ayın onaylı bordrosundan alındı/)).toBeInTheDocument();

  const comparison = await region("Müşavirin programındaki bordro");
  expect(comparison.getByRole("row", { name: "Brüt kazanç 46.000,00 TL 46.000,00 TL Tutuyor" })).toBeInTheDocument();
  expect(comparison.getByRole("row", { name: "Net ücret 34.059,66 TL 34.060,00 TL 0,34 TL" })).toBeInTheDocument();
  expect(comparison.queryByText("Kesilen damga vergisi")).toBeNull();
});

test("asgari ücret istisnası uygulanmayan kişide bu açıkça yazar, uygulananda ve hesaplanamayanda yazmaz", async () => {
  const open = async (shown: Partial<Payslip>) => {
    serverWith({ [`GET ${PERSON}`]: { body: { ...detail, payslips: [{ ...payslip, ...shown }] } } });
    const view = renderApp(PERSON_PAGE);
    const text = (await region("Hesap")).queryByText(/Asgari ücret istisnası uygulanmadı.*"Uygulanmıyor" seçili/);
    const isShown = text !== null;
    view.unmount();
    return isShown;
  };

  expect(await open({ appliesMinimumWageExemption: false, amounts: { ...payslip.amounts!, incomeTaxExemption: 0, stampTaxExemption: 0 } })).toBe(true);
  expect(await open({})).toBe(false);
  expect(await open({ appliesMinimumWageExemption: null, amounts: null, comparison: [], refusals: ["Ücret girilmemiş."] })).toBe(false);
});

test("girdiler yazılır; okunamayan tutar gönderilmez, boş matrah sıfır sayılmaz", async () => {
  const debts = [{ garnishmentId: 3, office: "Deneme İcra Dairesi", fileNumber: "2026/1" }];
  const refused = { ...payslip, amounts: null, comparison: [], refusals: ["Ekim 2026 bordrosu onaylı değil."] };
  const server = serverWith({ [`GET ${PERSON}`]: { body: { ...detail, payslips: [refused], debts } }, [`PUT ${PERSON}/girdiler`]: { status: 204 } });
  const { user } = renderApp(PERSON_PAGE);
  expect(await screen.findByText("Ekim 2026 bordrosu onaylı değil.")).toBeInTheDocument();

  await user.click(screen.getByRole("button", { name: "Girdileri düzelt" }));
  const form = await region("Ayın girdileri");
  await user.type(form.getByLabelText("İkramiye ve prim (TL)"), "1500.50");
  await user.type(form.getByLabelText(/Deneme İcra Dairesi 2026\/1/), "0");
  await user.click(form.getByRole("button", { name: "Kaydet" }));
  expect(await form.findByText("Tutarı 1.250 ya da 1.250,50 gibi yazın.")).toBeInTheDocument();
  expect(server.sent(`PUT ${PERSON}/girdiler`)).toHaveLength(0);

  await user.clear(form.getByLabelText("İkramiye ve prim (TL)"));
  await user.type(form.getByLabelText("İkramiye ve prim (TL)"), "1.500,50");
  await user.click(form.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Girdiler kaydedildi.")).toBeInTheDocument();
  expect(server.sent(`PUT ${PERSON}/girdiler`)[0]!.body).toEqual({
    version: null,
    values: {
      bonus: "1500.50", transportAllowance: "0", otherEarnings: "0", otherDeductions: "0", taxBaseBefore: null, minimumWageTaxBaseBefore: null,
      paidDebts: [{ garnishmentId: 3, amount: "0" }],
    },
  });
});

test("müşavirin tutarları elle yazılır; boş kalem gönderilmez, onaylı ayda form açılmaz", async () => {
  const server = serverWith({ [`PUT ${PERSON}/dokum`]: { status: 204 } });
  const view = renderApp(PERSON_PAGE);
  await view.user.click(await screen.findByRole("button", { name: "Tutarları yaz" }));
  await view.user.clear(screen.getByLabelText("Brüt kazanç (TL)"));
  await view.user.type(screen.getByLabelText("Net ödenen (TL)"), "33.309,66");
  await view.user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Tutarlar kaydedildi.")).toBeInTheDocument();
  expect(server.sent(`PUT ${PERSON}/dokum`)[0]!.body).toEqual({
    version: "d1", amounts: [{ line: "NetPay", amount: "34060.00" }, { line: "AmountPayable", amount: "33309.66" }],
  });
  view.unmount();

  serverWith({ [`GET ${PERSON}`]: { body: { ...detail, state: "Approved" } } });
  renderApp(PERSON_PAGE);
  expect((await screen.findAllByText(/Bordro onaylı/))).toHaveLength(2);
  expect(screen.queryByRole("button", { name: "Tutarları yaz" })).toBeNull();
  expect(screen.queryByRole("button", { name: "Girdileri düzelt" })).toBeNull();
});

test("bordro ayarı seçilmeden varsayılan gösterilmez, açık aydan başlayarak yazılır", async () => {
  const server = serverWith({ [`GET ${SETTINGS}`]: { body: [] }, [`PUT ${SETTINGS}/2026-11-01`]: { status: 204 } });
  const { user } = renderApp(PAGE);
  const list = await region("Bordro ayarları");
  await user.click(await list.findByRole("button", { name: "Bordro ayarı ekle" }));
  expect(screen.getByLabelText("Yemek yardımı nasıl ödeniyor")).toHaveValue("");
  await user.selectOptions(screen.getByLabelText("Yemek yardımı nasıl ödeniyor"), "Cash");
  await user.selectOptions(screen.getByLabelText("İşveren indirimi"), "Manufacturing");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByText("Bordro ayarı kaydedildi.")).toBeInTheDocument();
  expect(server.sent(`PUT ${SETTINGS}/2026-11-01`)[0]!.body).toEqual({ version: null, mealPayment: "Cash", employerDiscount: "Manufacturing" });
});

test("halka tutarlar karşılaştırılmadan tutma saymaz; ortak neden bir kez yazar ve ayarlara götürür", async () => {
  const refusal = "Firmanın işveren indirimi seçilmemiş. Bordro ayarlarından seçin.";
  const refused = { ...burak, refusals: [refusal] };
  const uncompared = { ...ayse, comparison: "NotEntered" } as const;
  serverWith({
    [`GET ${MONTH}`]: { body: { ...draft, settings: null, people: [uncompared, refused, { ...refused, employeeId: 7, firstName: "Can", refusals: ["Ücret girilmemiş.", refusal] }] } },
    [`GET ${SETTINGS}`]: { body: [] },
  });
  const view = renderApp(PAGE);

  expect((await screen.findByText("hesaplandı")).parentElement).toHaveTextContent("1/3hesaplandı");
  expect(screen.queryByText("müşavirle tutuyor")).toBeNull();
  expect(screen.getAllByText(refusal)).toHaveLength(1);
  expect(screen.getByText("2 kişi hesaplanamadı")).toBeInTheDocument();
  expect(screen.getByRole("row", { name: /^Can Yılmaz Ücret girilmemiş\. Yok/ })).toBeInTheDocument();
  await view.user.click(screen.getByRole("button", { name: "Bordro ayarlarını aç" }));
  expect(screen.getByRole("region", { name: "Bordro ayarları" }).parentElement).toHaveFocus();
  view.unmount();

  serverWith({ [`GET ${MONTH}`]: { body: { ...draft, people: [ayse, { ...ayse, employeeId: 6, comparison: "Differs", differences: 1 }] } } });
  renderApp(PAGE);
  expect((await screen.findByText("müşavirle tutuyor")).parentElement).toHaveTextContent("1/2");
  expect(screen.queryByText(/hesaplanamadı$/)).toBeNull();
});

test("bordrodan kapanışa, kapalı aydan puantaja aynı ayda geçilir", async () => {
  serverWith({
    "GET /firmalar/12/ay-kapanislari/2026-11-01": { body: {
      state: "Closed", people: 2, fingerprint: null, items: [], movements: [], laterChanges: [],
      history: [{ id: 7, closedAtUtc: "2026-12-02T07:30:00Z", closedBy: "Defne Ak", people: 2, reopening: null }],
    } },
  });
  const { user } = renderApp(PAGE);

  await user.click(await screen.findByRole("link", { name: "Ay kapanışını aç" }));
  expect(await screen.findByRole("link", { name: "Puantaj: Kasım 2026" })).toHaveAttribute("href", "/app/f/12/puantaj?ay=2026-11");
  expect(screen.getByRole("link", { name: "Bordroya geç" })).toHaveAttribute("href", PAGE);
});
