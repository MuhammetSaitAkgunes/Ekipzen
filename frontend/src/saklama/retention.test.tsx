import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import type { Role } from "../api/companies";
import type { Erasure, ExpiredDocument, ExpiredPerson, RetentionSetting } from "../api/retention";
import { startSession } from "../api/session";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";

const ADDRESS = "/app/f/12/saklama-suresi";
const EXPIRED = "GET /firmalar/12/saklama-suresi/dolanlar?page=1";
const ERASE = "POST /firmalar/12/personel/5/saklama-suresi/sil";

const setting: RetentionSetting = {
  years: 5, currentId: null, history: [],
  minimums: [
    { years: 10, start: "NextCalendarYear", checkedOn: "2026-12-30", types: ["sgk_entry"], sources: [{ title: "Örnek Kanun md. 1", publishedOn: "2025-03-13", url: "https://ornek.gov.tr/kanun" }] },
    { years: 15, start: "LeavingDay", checkedOn: "2026-12-30", types: ["health_report"], sources: [{ title: "Örnek Yönetmelik md. 7", publishedOn: "2012-12-29", url: "https://ornek.gov.tr/yonetmelik" }] },
  ],
};
const photo: ExpiredDocument = {
  id: 3, state: "OnFile", version: "AAE=", type: "photo", fileName: "vesikalik.jpg", addedAtUtc: "2015-01-05T09:00:00Z", keptUntil: "2021-06-30", unreadable: false,
};
/** Aynı numaralı gönderi: ikisi ayrı kayıttır. */
const refused: ExpiredDocument = { ...photo, state: "SubmissionRejected", version: null, type: "diploma", fileName: "diploma.pdf" };
const ayse: ExpiredPerson = { employeeId: 5, firstName: "Ayşe", lastName: "Yılmaz", leftOn: "2016-06-30", documents: [photo, refused] };
const erasure: Erasure = {
  id: 1, employeeId: 5, firstName: "Ayşe", lastName: "Yılmaz", type: "photo", isSubmission: false,
  approvedAtUtc: "2026-12-29T21:15:00Z", approvedByName: "Fatma Demir", approvedByEmail: "fatma@ornek.test", fileRemovedAtUtc: "2026-12-29T21:15:01Z",
};
const pageOf = <T,>(items: T[], total = items.length) => ({ body: { items, total, page: 1, pageSize: 25 } });

const serverWith = (handlers: Parameters<typeof fakeServer>[0] = {}, role: Role = "CompanyAdmin") => fakeServer({
  "GET /firmalar": { body: [] },
  "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role } },
  "GET /firmalar/12/belge-turleri": {
    body: [{ code: "all", name: "Hepsi", types: [["photo", "Fotoğraf"], ["diploma", "Diploma"], ["sgk_entry", "SGK giriş"], ["health_report", "Sağlık raporu"]]
      .map(([code, name]) => ({ code, name, requirement: "Optional", hasExpiry: false })) }],
  },
  "GET /firmalar/12/saklama-suresi": { body: setting },
  [EXPIRED]: pageOf([ayse]),
  "GET /firmalar/12/saklama-suresi/silinenler?page=1": pageOf([]),
  "GET /firmalar/12/saklama-suresi/silinenler?unfinished=true&pageSize=1": pageOf([]),
  ...handlers,
});

const pick = async (name: RegExp) => screen.findByRole("checkbox", { name });
const eraseButton = (name: string | RegExp) => within(screen.getByRole("group", { name: "Ayşe Yılmaz" })).getByRole("button", { name });

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("süre, süresi dolanlar ve yasal süreler kaynağıyla görünür", async () => {
  serverWith();
  renderApp(ADDRESS);

  expect(await pick(/^Fotoğraf ?vesikalik\.jpg ?Süresi 30 Haziran 2021 günü doldu$/)).not.toBeChecked();
  expect(await pick(/^Diploma ?Reddedilmiş gönderi ?diploma\.pdf/)).toBeInTheDocument();
  expect(screen.getByText("5 yıl").closest("p")).toHaveTextContent("İşten ayrılanın belgeleri 5 yıl saklanır.");
  expect(screen.getByRole("link", { name: "Ayşe Yılmaz" })).toHaveAttribute("href", "/app/f/12/personel/5");
  const longer = within(await screen.findByRole("region", { name: "Daha uzun saklananlar" }));
  expect(longer.getByRole("heading", { name: "Ayrılıştan sonra en az 10 yıl, ertesi yılın başından" })).toBeInTheDocument();
  expect(longer.getByText("Sağlık raporu")).toBeInTheDocument();
  expect(longer.getByRole("link", { name: "Örnek Kanun md. 1" })).toHaveAttribute("href", "https://ornek.gov.tr/kanun");
  expect(screen.getByText("Henüz silinen belge yok.")).toBeInTheDocument();
  expect(screen.queryByRole("region", { name: "Süre değişiklikleri" })).toBeNull();
});

test("silme ayrıca onay ister; yalnız seçilenler görülen sürümleriyle gider, sonra liste yenilenir", async () => {
  let isErased = false;
  const { sent } = serverWith({
    [EXPIRED]: () => pageOf(isErased ? [{ ...ayse, documents: [photo] }] : [ayse]),
    [ERASE]: () => { isErased = true; return { body: { filesRemaining: 0 } }; },
  });
  const { user } = renderApp(ADDRESS);
  const diploma = await pick(/^Diploma/);
  expect(eraseButton("Seçilenleri sil")).toBeDisabled();

  await user.click(diploma);
  await user.click(eraseButton("Seçilen 1 belgeyi sil"));
  const dialog = within(screen.getByRole("dialog", { name: "1 belge kalıcı silinsin mi?" }));
  expect(dialog.getByText("Ayşe Yılmaz: Diploma.")).toBeInTheDocument();
  expect(dialog.getByText("Ekipzen'den geri getirilemez.").closest(".ez-notice--danger")).not.toBeNull();
  expect(dialog.getByRole("button", { name: "Vazgeç" })).toHaveFocus();
  expect(dialog.getByRole("button", { name: "1 belgeyi kalıcı sil" })).toBeDisabled();
  expect(sent(ERASE)).toHaveLength(0);

  await user.click(dialog.getByRole("checkbox", { name: "Geri getirilemeyeceğini biliyorum" }));
  await user.click(dialog.getByRole("button", { name: "1 belgeyi kalıcı sil" }));

  // Sonuç, kişinin baktığı pencerede yazar; odak da orada kalır.
  expect(await dialog.findByText("Ayşe Yılmaz: 1 belge kalıcı silindi.")).toBeInTheDocument();
  expect(dialog.getByRole("button", { name: "Listeye dön" })).toHaveFocus();
  expect(sent(ERASE).map(({ body }) => body)).toEqual([{ documents: [], submissions: [{ id: 3, state: "SubmissionRejected" }], confirmedPermanent: true }]);
  await user.click(dialog.getByRole("button", { name: "Listeye dön" }));
  await waitFor(() => expect(screen.queryByRole("checkbox", { name: /^Diploma/ })).toBeNull());
  expect(screen.queryByRole("dialog")).toBeNull();
});

test("hepsi seçilince belge ve gönderi ayrı gider", async () => {
  const { sent } = serverWith({ [ERASE]: { body: { filesRemaining: 0 } } });
  const { user } = renderApp(ADDRESS);
  await pick(/^Fotoğraf/);

  await user.click(eraseButton("Hepsini seç"));
  await user.click(eraseButton("Seçilen 2 belgeyi sil"));
  await user.click(screen.getByRole("checkbox", { name: "Geri getirilemeyeceğini biliyorum" }));
  await user.click(screen.getByRole("button", { name: /belgeyi kalıcı sil$/ }));

  await waitFor(() => expect(sent(ERASE).map(({ body }) => body)).toEqual([{ documents: [{ id: 3, version: "AAE=" }], submissions: [{ id: 3, state: "SubmissionRejected" }], confirmedPermanent: true }]));
});

test("belge arada değişmişse hiçbiri silinmez, neden pencerede yazar ve liste yeniden okunur", async () => {
  const { sent } = serverWith({ [ERASE]: problem(409, "Seçtiklerinizden biri değişti.", { code: "record_changed" }) });
  const { user } = renderApp(ADDRESS);
  await user.click(await pick(/^Fotoğraf/));
  await user.click(eraseButton("Seçilen 1 belgeyi sil"));
  await user.click(screen.getByRole("checkbox", { name: "Geri getirilemeyeceğini biliyorum" }));
  await user.click(screen.getByRole("button", { name: /belgeyi kalıcı sil$/ }));

  const dialog = within(await screen.findByRole("dialog", { name: "Hiçbir belge silinmedi" }));
  expect(dialog.getByRole("alert")).toHaveTextContent("Seçtiklerinizden biri değişti.");
  expect(dialog.getByRole("button", { name: "Listeye dön" })).toHaveFocus();
  await waitFor(() => expect(sent(EXPIRED)).toHaveLength(2));
  expect(screen.queryByText(/kalıcı silindi/)).toBeNull();
});

test.each([
  ["belge düzeltilince", /^Fotoğraf/, { ...ayse, documents: [{ ...photo, version: "AAI=" }, refused] }],
  ["gönderi sonuçlanınca", /^Diploma/, { ...ayse, documents: [photo, { ...refused, state: "SubmissionTakenBack" }] }],
] satisfies [string, RegExp, ExpiredPerson][])("arada %s eski seçim düşer", async (_, document, changed) => {
  let isChanged = false;
  serverWith({
    [EXPIRED]: () => pageOf([isChanged ? changed : ayse]),
    [ERASE]: () => { isChanged = true; return problem(409, "Seçtiklerinizden biri değişti.", { code: "record_changed" }); },
  });
  const { user } = renderApp(ADDRESS);
  await user.click(await pick(document));
  await user.click(eraseButton("Seçilen 1 belgeyi sil"));
  await user.click(screen.getByRole("checkbox", { name: "Geri getirilemeyeceğini biliyorum" }));
  await user.click(screen.getByRole("button", { name: "1 belgeyi kalıcı sil" }));
  await user.click(await screen.findByRole("button", { name: "Listeye dön" }));

  expect(await pick(document)).not.toBeChecked();
  expect(eraseButton("Seçilenleri sil")).toBeDisabled();
});

test("yanıtı gelmeyen silme pencerede kalır, aynı istek yinelenir", async () => {
  let call = 0;
  const { sent } = serverWith({ [ERASE]: () => (++call === 1 ? problem(500, "Internal") : { body: { filesRemaining: 0 } }) });
  const { user } = renderApp(ADDRESS);
  await user.click(await pick(/^Fotoğraf/));
  await user.click(eraseButton("Seçilen 1 belgeyi sil"));
  await user.click(screen.getByRole("checkbox", { name: "Geri getirilemeyeceğini biliyorum" }));
  await user.click(screen.getByRole("button", { name: /belgeyi kalıcı sil$/ }));
  expect(await within(screen.getByRole("dialog")).findByRole("alert")).toBeInTheDocument();

  await user.click(screen.getByRole("button", { name: /belgeyi kalıcı sil$/ }));

  expect(await screen.findByText("Ayşe Yılmaz: 1 belge kalıcı silindi.")).toBeInTheDocument();
  const [first, second] = sent(ERASE);
  expect(second!.body).toEqual(first!.body);
});

test("süre değiştirilir, görülen seçimin numarası gider ve değişiklik geçmişte görünür", async () => {
  let years = 5;
  const { sent } = serverWith({
    "GET /firmalar/12/saklama-suresi": () => ({
      body: years === 5 ? setting : { ...setting, years, currentId: 1, history: [{ years, setAtUtc: "2026-12-30T08:00:00Z", setByName: "Fatma Demir" }] },
    }),
    "PUT /firmalar/12/saklama-suresi": () => { years = 8; return { body: setting }; },
  });
  const { user } = renderApp(ADDRESS);
  await user.click(await screen.findByRole("button", { name: "Süreyi değiştir" }));
  const field = screen.getByRole("spinbutton", { name: "Kaç yıl saklansın?" });
  expect(field).toHaveValue(5);
  expect(screen.getByRole("button", { name: "Süreyi kaydet" })).toBeDisabled();

  await user.clear(field);
  await user.type(field, "8");
  await user.click(screen.getByRole("button", { name: "Süreyi kaydet" }));

  expect(await screen.findByText("Saklama süresi 8 yıl oldu.")).toBeInTheDocument();
  expect(sent("PUT /firmalar/12/saklama-suresi").map(({ body }) => body)).toEqual([{ years: 8, seenId: null }]);
  const history = within(await screen.findByRole("region", { name: "Süre değişiklikleri" }));
  expect(history.getByText("Fatma Demir, 30 Aralık 2026 11:00")).toBeInTheDocument();
});

test("silinenler kimin onayladığını yazar; diskte kalan dosya için yeniden denenir", async () => {
  let isWaiting = true;
  const waiting = { ...erasure, id: 2, type: "diploma", isSubmission: true, fileRemovedAtUtc: null };
  const { sent } = serverWith({
    [EXPIRED]: pageOf([]),
    "GET /firmalar/12/saklama-suresi/silinenler?page=1": () => pageOf(isWaiting ? [waiting, erasure] : [erasure]),
    "GET /firmalar/12/saklama-suresi/silinenler?unfinished=true&pageSize=1": () => pageOf(isWaiting ? [waiting] : []),
    "POST /firmalar/12/saklama-suresi/tamamla": () => { isWaiting = false; return { body: { filesRemaining: 0 } }; },
  });
  const { user } = renderApp(ADDRESS);

  const [first, second] = (await screen.findAllByRole("row")).slice(1);
  expect(first).toHaveTextContent("DiplomaÇalışanın gönderdiğiDosyası diskte bekliyor");
  // Türkiye saatiyle: UTC 21.15 ertesi gündür.
  expect(second).toHaveTextContent("30 Aralık 2026 00:15FotoğrafAyşe YılmazFatma Demirfatma@ornek.test");
  expect(screen.getByText("Süresi dolan belge yok.")).toBeInTheDocument();
  expect(await screen.findByText(/Silinen 1 belgenin dosyası diskten henüz kaldırılamadı/)).toBeInTheDocument();

  await user.click(screen.getByRole("button", { name: "Yeniden dene" }));

  await waitFor(() => expect(screen.queryByText(/henüz kaldırılamadı/)).toBeNull());
  expect(sent("POST /firmalar/12/saklama-suresi/tamamla")).toHaveLength(1);
});

test("listenin sonundaki kişinin bütün belgeleri silinince odak listede kalır, kaldırılamayan dosya söylenir", async () => {
  let isErased = false;
  serverWith({
    [EXPIRED]: () => pageOf(isErased ? [{ ...ayse, employeeId: 6, firstName: "Can" }] : [{ ...ayse, employeeId: 6, firstName: "Can" }, ayse]),
    [ERASE]: () => { isErased = true; return { body: { filesRemaining: 2 } }; },
  });
  const { user } = renderApp(ADDRESS);
  await screen.findByRole("group", { name: "Ayşe Yılmaz" });
  await user.click(eraseButton("Hepsini seç"));
  await user.click(eraseButton("Seçilen 2 belgeyi sil"));
  await user.click(screen.getByRole("checkbox", { name: "Geri getirilemeyeceğini biliyorum" }));
  await user.click(screen.getByRole("button", { name: "2 belgeyi kalıcı sil" }));
  expect(await screen.findByText(/2 dosya diskten henüz kaldırılamadı/)).toBeInTheDocument();

  await user.click(screen.getByRole("button", { name: "Listeye dön" }));

  expect(screen.queryByRole("dialog")).toBeNull();
  expect(screen.queryByRole("group", { name: "Ayşe Yılmaz" })).toBeNull();
  expect(screen.getByRole("group", { name: "Can Yılmaz" }).closest("[tabindex='-1']")).toHaveFocus();
});

test("sonraki sayfada listenin başı görünür ve odak listededir", async () => {
  serverWith({
    [EXPIRED]: pageOf([ayse], 26),
    "GET /firmalar/12/saklama-suresi/dolanlar?page=2": pageOf([{ ...ayse, employeeId: 6, firstName: "Can" }], 26),
  });
  const scrolled = vi.spyOn(Element.prototype, "scrollIntoView");
  const { user } = renderApp(ADDRESS);

  await user.click(await screen.findByRole("button", { name: "Sonraki" }));

  expect((await screen.findByRole("group", { name: "Can Yılmaz" })).closest("[tabindex='-1']")).toHaveFocus();
  expect(scrolled).toHaveBeenCalledTimes(1);
});

test("müşavir menüde görmez, adresi yazsa da hiçbir şey sorulmaz", async () => {
  const { calls } = serverWith({}, "Advisor");
  renderApp(ADDRESS);

  expect(await screen.findByText("Bu sayfayı yalnız firmanın yetkilisi görür.")).toBeInTheDocument();
  expect(screen.queryByRole("link", { name: "Saklama süresi" })).toBeNull();
  expect(screen.getByRole("link", { name: "Firmanın başlangıcına dön" })).toHaveAttribute("href", "/app/f/12");
  expect(calls.filter(({ path }) => path.includes("saklama-suresi"))).toEqual([]);
});

test("yetkili sayfaya menüden gelir", async () => {
  serverWith();
  const { user, address } = renderApp("/app/f/12/belge-erisimleri");

  await user.click(await screen.findByRole("link", { name: "Saklama süresi" }));

  expect(address()).toBe(ADDRESS);
});
