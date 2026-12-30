import { act, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import type { Employee, EmployeeCard, EmployeeListItem } from "../api/employees";
import { startSession } from "../api/session";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import type { WorkDay } from "../api/leaves";
import { cardSections, countBlanks } from "./fields";
import { describeService } from "./service";

const LIST = "POST /firmalar/12/personel/ara";
const CREATE = "POST /firmalar/12/personel";

const empty = Object.fromEntries(cardSections.flatMap((s) => s.fields).map((f) => [f.name, null])) as EmployeeCard;
const ayse: Employee = {
  id: 5,
  version: "AAE=",
  employee: { ...empty, firstName: "Ayşe", lastName: "Yılmaz", nationalId: "11111111110", hireDate: "2026-01-05", contractType: "Indefinite", iban: "TR330006100519786457841326" },
  pastEmployments: [],
};
const row = (id: number, firstName: string, extra: Partial<EmployeeListItem> = {}): EmployeeListItem => ({
  id, firstName, lastName: "Deneme", jobTitle: null, department: null, hireDate: "2026-01-05", terminationDate: null, hasNationalId: true, ...extra,
});
const page = (items: EmployeeListItem[], total = items.length, no = 1) => ({ body: { items, total, page: no, pageSize: 25 } });

const serverWith = (handlers: Parameters<typeof fakeServer>[0]) =>
  fakeServer({
    "GET /firmalar": { body: [{ id: 12, name: "Defne A.Ş.", role: "Advisor", available: true }] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "Advisor" } },
    [LIST]: page([]),
    "GET /firmalar/12/personel/kodlar": { body: { terminationReasons: [{ code: "03", name: "İstifa" }, { code: "10", name: "Ölüm" }], incentives: [] } },
    ...handlers,
  });

const fillRequired = async (user: ReturnType<typeof renderApp>["user"]) => {
  await user.type(await screen.findByLabelText("Ad"), "Ayşe");
  await user.type(screen.getByLabelText("Soyad"), "Yılmaz");
  await user.type(screen.getByLabelText("İşe giriş tarihi"), "2026-01-05");
};

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("liste çalışanı ve ayrılanı durumuyla gösterir, menüden açılır", async () => {
  serverWith({ [LIST]: page([row(1, "Zeynep", { hasNationalId: false }), row(2, "Ali", { terminationDate: "2026-11-30" })]) });
  const { user, address } = renderApp("/app/f/12");

  await user.click(await screen.findByRole("link", { name: "Personel" }));

  expect(await screen.findByRole("row", { name: /Zeynep Deneme.*TC eksik.*5 Ocak 2026.*Çalışıyor/ })).toBeInTheDocument();
  expect(screen.getByRole("row", { name: /Ali Deneme.*5 Ocak 2026.*Ayrıldı: 30 Kasım 2026/ })).toBeInTheDocument();
  expect(screen.getAllByText("TC eksik")).toHaveLength(1);
  expect(screen.getByRole("link", { name: "Ali Deneme" })).toHaveAttribute("href", "/app/f/12/personel/2");
  expect(address()).toBe("/app/f/12/personel");
});

test("arama gövdeyle gider, adrese yazılmaz; TC'nin parçasıyla aranmaz", async () => {
  const server = serverWith({
    [LIST]: ({ body }) => ((body as { search: string }).search ? page([]) : page([row(1, "Zeynep")])),
  });
  const { user, router } = renderApp("/app/f/12/personel");
  await screen.findByText("Zeynep Deneme");

  await user.type(screen.getByLabelText("Ara"), "111 111");
  expect(screen.getByText("TC ile aramak için 11 hanenin tamamını yazın.")).toBeInTheDocument();
  await user.type(screen.getByLabelText("Ara"), " 111 10");

  expect(await screen.findByText("Uyan personel yok")).toBeInTheDocument();
  expect(server.sent(LIST).map((call) => (call.body as { search: string }).search)).toEqual(["", "111 111 111 10"]);
  expect(router.state.location).toMatchObject({ pathname: "/app/f/12/personel", search: "", hash: "" });
});

test("karttan geri dönünce arama, durum ve sayfa yerinde durur", async () => {
  const server = serverWith({
    [LIST]: ({ body }) => page([row(5, "Ayşe")], 60, (body as { page: number }).page),
    "GET /firmalar/12/personel/5": { body: ayse },
  });
  const { user, router } = renderApp("/app/f/12/personel");
  await user.type(await screen.findByLabelText("Ara"), "ay");
  await waitFor(() => expect(server.sent(LIST).at(-1)?.body).toEqual({ search: "ay", status: null, page: 1 }));
  await user.selectOptions(screen.getByLabelText("Durum"), "Çalışanlar");
  await user.click(await screen.findByRole("button", { name: "Sonraki" }));
  await screen.findByText("60 personel, sayfa 2 / 3");
  expect(server.sent(LIST).at(-1)?.body).toEqual({ search: "ay", status: "Active", page: 2 });

  await user.click(screen.getByRole("link", { name: "Ayşe Deneme" }));
  await screen.findByRole("heading", { name: "Ayşe Yılmaz" });
  await router.navigate(-1);

  expect(await screen.findByText("60 personel, sayfa 2 / 3")).toBeInTheDocument();
  expect(screen.getByLabelText("Ara")).toHaveValue("ay");
  expect(screen.getByLabelText("Durum")).toHaveValue("Active");
});

test("personel eklenir ve kartı açılır; boş alanlar boş gider", async () => {
  const server = serverWith({ [CREATE]: { body: ayse } });
  const { user, address } = renderApp("/app/f/12/personel");
  await user.click(await screen.findByRole("link", { name: "Personel ekle" }));

  await fillRequired(user);
  await user.selectOptions(screen.getByLabelText("Sözleşme türü"), "Belirsiz süreli");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByRole("heading", { name: "Ayşe Yılmaz" })).toBeInTheDocument();
  expect(screen.getByText("Kaydedildi.")).toBeInTheDocument();
  expect(address()).toBe("/app/f/12/personel/5");
  expect(server.sent(CREATE)[0]!.body).toEqual({
    requestId: expect.stringMatching(/^[0-9a-f-]{36}$/),
    employee: { ...empty, firstName: "Ayşe", lastName: "Yılmaz", hireDate: "2026-01-05", contractType: "Indefinite" },
  });
});

test("bağlantı koparsa kişi yeniden gönderir, gönderim aynı numarayı taşır", async () => {
  let broken = true;
  const server = serverWith({ [CREATE]: () => (broken ? problem(503, "Firmanın verisine şu an ulaşılamıyor.") : { body: ayse }) });
  const { user } = renderApp("/app/f/12/personel/yeni");
  await fillRequired(user);

  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("ikinci bir kayıt oluşmaz");
  expect(screen.getByLabelText("Ad")).toHaveValue("Ayşe");
  broken = false;
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  await screen.findByRole("heading", { name: "Ayşe Yılmaz" });
  const [first, second] = server.sent(CREATE).map((call) => (call.body as { requestId: string }).requestId);
  expect(second).toBe(first);
});

test("her yeni form kendi gönderim numarasını alır", async () => {
  const server = serverWith({ [CREATE]: { body: ayse } });
  const { user, router } = renderApp("/app/f/12/personel/yeni");
  await fillRequired(user);
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByText("Kaydedildi.");

  await router.navigate("/app/f/12/personel/yeni");
  await fillRequired(user);
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByText("Kaydedildi.");

  const [first, second] = server.sent(CREATE).map((call) => (call.body as { requestId: string }).requestId);
  expect(second).not.toBe(first);
});

test("doğrulama hatası kendi kutusunun altında görünür ve kutu odaklanır", async () => {
  serverWith({ [CREATE]: problem(400, "Doğrulama hatası.", { errors: { "Employee.NationalId": ["TC kimlik numarası geçersiz."] } }) });
  const { user } = renderApp("/app/f/12/personel/yeni");
  await fillRequired(user);
  await user.type(screen.getByLabelText("TC kimlik no"), "12345678901");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  const box = await screen.findByRole("textbox", { name: "TC kimlik no" });
  await waitFor(() => expect(box).toHaveFocus());
  expect(box).toHaveAccessibleDescription(expect.stringContaining("TC kimlik numarası geçersiz."));
});

test("tarih kutuları dört haneden uzun yılı almaz; sunucunun okuyamadığı değer Türkçe anlatılır", async () => {
  serverWith({
    [CREATE]: problem(400, "One or more validation errors occurred.", {
      errors: { command: ["The command field is required."], "$.employee.birthDate": ["The JSON value could not be converted to System.DateOnly."] },
    }),
  });
  const { user } = renderApp("/app/f/12/personel/yeni");
  await fillRequired(user);
  for (const label of ["Doğum tarihi", "İşe giriş tarihi", "İşten ayrılış tarihi"]) {
    expect(screen.getByLabelText(label)).toHaveAttribute("max", "9999-12-31");
  }
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByRole("alert")).toHaveTextContent(/^Girilen değerlerden biri okunamadı/);
  expect(screen.queryByText(/JSON|required/)).toBeNull();
});

test("kayıtlı TC'de var olan karta bağlantı verilir", async () => {
  serverWith({ [CREATE]: problem(409, "Bu TC kimlik numarasıyla kayıtlı bir personel var: Ayşe Yılmaz.", { code: "national_id_in_use", recordId: 5 }) });
  const { user } = renderApp("/app/f/12/personel/yeni");
  await fillRequired(user);
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByRole("alert")).toHaveTextContent("kayıtlı bir personel var: Ayşe Yılmaz.");
  expect(screen.getByRole("link", { name: "Kartı aç" })).toHaveAttribute("href", "/app/f/12/personel/5");
});

test("kart okunur, düzeltme okunan sürümle gider", async () => {
  const fixed: Employee = { ...ayse, version: "AAI=", employee: { ...ayse.employee, terminationDate: "2026-11-30" } };
  const server = serverWith({ "GET /firmalar/12/personel/5": { body: ayse }, "PUT /firmalar/12/personel/5": { body: fixed } });
  const { user } = renderApp("/app/f/12/personel/5");

  const identity = within(await screen.findByRole("region", { name: "Bilgiler" }));
  expect(identity.getByText("11111111110")).toBeInTheDocument();
  expect(screen.getByText("TR33 0006 1005 1978 6457 8413 26")).toBeInTheDocument();
  expect(screen.getByText("Belirsiz süreli")).toBeInTheDocument();
  await user.click(screen.getByRole("link", { name: "Düzelt" }));
  await user.type(await screen.findByLabelText("İşten ayrılış tarihi"), "2026-11-30");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByText("Ayrıldı: 30 Kasım 2026")).toBeInTheDocument();
  expect(server.sent("PUT /firmalar/12/personel/5")[0]!.body).toEqual({ version: "AAE=", employee: fixed.employee, datesWereWrong: false });
});

test("birleşik yazılmış eski öğrenim formda durur ama yeni kartta seçilemez; cinsiyet boş bırakılabilir", async () => {
  const saved: Employee = { ...ayse, employee: { ...ayse.employee, educationLevel: "HigherEducation" } };
  const server = serverWith({ "GET /firmalar/12/personel/5": { body: saved }, "PUT /firmalar/12/personel/5": { body: saved } });
  const { user, router } = renderApp("/app/f/12/personel/5/duzelt");

  expect(await screen.findByLabelText("Öğrenim durumu")).toHaveDisplayValue("Yüksekokul ya da üniversite (hangisi belirtilmemiş)");
  await user.selectOptions(screen.getByLabelText("Öğrenim durumu"), "Yüksekokul");
  expect(screen.queryByRole("option", { name: /hangisi belirtilmemiş/ })).not.toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  expect(await screen.findByRole("region", { name: "Bilgiler" })).toBeInTheDocument();
  expect(server.sent("PUT /firmalar/12/personel/5")[0]!.body).toMatchObject({ employee: { educationLevel: "College", gender: null } });

  await router.navigate("/app/f/12/personel/yeni");
  expect(await screen.findByLabelText("Cinsiyet")).toHaveDisplayValue("Seçilmedi");
  expect(screen.queryByRole("option", { name: /hangisi belirtilmemiş/ })).not.toBeInTheDocument();
});

test("başkası değiştirdiyse form ezmez, güncel kart yeniden okunur", async () => {
  let current = ayse;
  const server = serverWith({
    "GET /firmalar/12/personel/5": () => ({ body: current }),
    "PUT /firmalar/12/personel/5": problem(409, "Bu kart siz düzeltirken başkası tarafından değiştirildi.", { code: "record_changed", recordId: 5 }),
  });
  const { user } = renderApp("/app/f/12/personel/5/duzelt");
  await user.type(await screen.findByLabelText("Görev"), "Uzman");
  current = { ...ayse, version: "AAI=", employee: { ...ayse.employee, department: "Depo" } };
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  await screen.findByRole("alert");
  await user.click(screen.getByRole("link", { name: "Kartı aç" }));

  expect(await screen.findByText("Depo")).toBeInTheDocument();
  expect(server.sent("PUT /firmalar/12/personel/5")).toHaveLength(1);
});

test.each(["99", "abc"])("firmada olmayan personel (%s) bulunamadı der", async (id) => {
  serverWith({ "GET /firmalar/12/personel/99": problem(404, "Personel bulunamadı.") });
  renderApp(`/app/f/12/personel/${id}`);

  expect(await screen.findByRole("heading", { name: "Personel bulunamadı" })).toBeInTheDocument();
});

const left: Employee = { ...ayse, employee: { ...ayse.employee, terminationDate: "2026-03-31", terminationReason: "03", jobTitle: "Uzman", phone: "0555 000 00 00" } };
const REHIRE = "POST /firmalar/12/personel/5/yeniden-ise-al";

test("ayrılan personel kartından yeniden işe alınır, önceki dönemi kartta kalır", async () => {
  const back: Employee = {
    ...left,
    version: "AAI=",
    employee: { ...left.employee, hireDate: "2026-06-01", terminationDate: null, terminationReason: null, jobTitle: "Şef" },
    pastEmployments: [{ id: 1, hireDate: "2026-01-05", terminationDate: "2026-03-31", terminationReason: "03", jobTitle: "Uzman", department: null, occupationCode: null, contractType: "Indefinite", workType: null }],
  };
  const server = serverWith({ "GET /firmalar/12/personel/5": { body: left }, [REHIRE]: { body: back } });
  const { user, address } = renderApp("/app/f/12/personel/5");
  await user.click(await screen.findByRole("link", { name: "Yeniden işe al" }));

  expect(await screen.findByText(/^5 Ocak 2026 - 31 Mart 2026 dönemi iş bilgileriyle kartta saklanır/)).toBeInTheDocument();
  expect(screen.getByLabelText("İşe giriş tarihi")).toHaveValue("");
  expect(screen.getByLabelText("İşten ayrılış tarihi")).toHaveValue("");
  expect(screen.getByLabelText("SGK ayrılış nedeni")).toHaveValue("");
  expect(screen.queryByText(/ayrılış nedeni yazılmamış/)).toBeNull();
  expect(screen.getByLabelText("Telefon")).toHaveValue("0555 000 00 00");
  await user.type(screen.getByLabelText("İşe giriş tarihi"), "2026-06-01");
  await user.clear(screen.getByLabelText("Görev"));
  await user.type(screen.getByLabelText("Görev"), "Şef");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  const past = within(await screen.findByRole("region", { name: "Önceki çalışma dönemleri" }));
  expect(past.getByRole("heading", { name: "5 Ocak 2026 - 31 Mart 2026" })).toBeInTheDocument();
  expect(past.getByText("Uzman")).toBeInTheDocument();
  expect(past.getByText("03 - İstifa")).toBeInTheDocument();
  expect(past.getByText("Belirsiz süreli")).toBeInTheDocument();
  expect(screen.getByText("Şef")).toBeInTheDocument();
  expect(screen.getByText("Çalışıyor")).toBeInTheDocument();
  expect(screen.queryByRole("link", { name: "Yeniden işe al" })).toBeNull();
  expect(address()).toBe("/app/f/12/personel/5");
  expect(server.sent(REHIRE)[0]!.body).toEqual({ requestId: expect.stringMatching(/^[0-9a-f-]{36}$/), version: "AAE=", employee: back.employee });
});

test("yanıtı gelmeyen yeniden işe alma aynı numara ve sürümle yinelenir", async () => {
  let broken = true;
  const server = serverWith({
    "GET /firmalar/12/personel/5": { body: left },
    [REHIRE]: () => (broken ? problem(503, "Firmanın verisine şu an ulaşılamıyor.") : { body: { ...left, employee: { ...left.employee, terminationDate: null } } }),
  });
  const { user } = renderApp("/app/f/12/personel/5/yeniden-ise-al");
  await user.type(await screen.findByLabelText("İşe giriş tarihi"), "2026-06-01");
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByRole("alert");
  broken = false;
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  await screen.findByText("Kaydedildi.");
  const [first, second] = server.sent(REHIRE).map((call) => call.body);
  expect(second).toEqual(first);
});

test("çalışan personel yeniden işe alınmaz; kartında düğmesi ve dönem bölümü yoktur", async () => {
  serverWith({ "GET /firmalar/12/personel/5": { body: ayse } });
  const { user } = renderApp("/app/f/12/personel/5/yeniden-ise-al");

  expect(await screen.findByRole("heading", { name: "Ayşe Yılmaz zaten çalışıyor" })).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Kaydet" })).toBeNull();
  await user.click(screen.getByRole("link", { name: "Kartı aç" }));

  await screen.findByText("Çalışıyor");
  expect(screen.queryByRole("link", { name: "Yeniden işe al" })).toBeNull();
  expect(screen.queryByRole("region", { name: "Önceki çalışma dönemleri" })).toBeNull();
});

test("düzeltme biten dönemi silecekse sorulur; kişi yanlış yazıldığını işaretlemeden kaydedilmez", async () => {
  const PUT = "PUT /firmalar/12/personel/5";
  const server = serverWith({
    "GET /firmalar/12/personel/5": { body: left },
    [PUT]: ({ body }) =>
      (body as { datesWereWrong: boolean }).datesWereWrong
        ? { body: { ...left, employee: { ...left.employee, terminationDate: null } } }
        : problem(409, "Bu değişiklik biten çalışma dönemini değiştirir ya da siler. Kaydedilmedi.", { code: "erases_finished_employment" }),
  });
  const { user } = renderApp("/app/f/12/personel/5/duzelt");
  expect(await screen.findByRole("link", { name: "yeniden işe alın" })).toHaveAttribute("href", "/app/f/12/personel/5/yeniden-ise-al");
  expect(screen.queryByRole("checkbox")).toBeNull();
  await user.clear(screen.getByLabelText("İşten ayrılış tarihi"));
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByRole("alert")).toHaveTextContent("biten çalışma dönemini değiştirir ya da siler");
  const box = screen.getByRole("checkbox", { name: /^Kişi geri dönmedi, tarih yanlış yazılmıştı/ });
  expect(box).not.toBeChecked();
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByRole("alert");
  await user.click(box);
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByText("Kaydedildi.")).toBeInTheDocument();
  expect(server.sent(PUT).map((call) => (call.body as { datesWereWrong: boolean }).datesWereWrong)).toEqual([false, false, true]);
});

test("çalışan personelin düzeltme formunda yeniden işe alma önerilmez", async () => {
  serverWith({ "GET /firmalar/12/personel/5": { body: ayse } });
  renderApp("/app/f/12/personel/5/duzelt");

  await screen.findByLabelText("Ad");
  expect(screen.queryByRole("link", { name: "yeniden işe alın" })).toBeNull();
});

test.each([false, true])("onay yalnız sorulan tarihler içindir; tarih değişince yeniden sorulur (arada başka hata: %s)", async (otherErrorFirst) => {
  const PUT = "PUT /firmalar/12/personel/5";
  let phoneError = false;
  const server = serverWith({
    "GET /firmalar/12/personel/5": { body: left },
    [PUT]: ({ body }) => {
      if (!(body as { datesWereWrong: boolean }).datesWereWrong) return problem(409, "Biten dönem.", { code: "erases_finished_employment" });
      return phoneError ? problem(400, "Doğrulama hatası.", { errors: { "Employee.Phone": ["Telefon geçersiz."] } }) : { body: left };
    },
  });
  const { user } = renderApp("/app/f/12/personel/5/duzelt");
  const save = () => user.click(screen.getByRole("button", { name: "Kaydet" }));
  await user.clear(await screen.findByLabelText("İşten ayrılış tarihi"));
  await save();
  await user.click(await screen.findByRole("checkbox"));
  if (otherErrorFirst) {
    phoneError = true;
    await save();
    await screen.findByText("Telefon geçersiz.");
    phoneError = false;
  }
  await user.clear(screen.getByLabelText("İşe giriş tarihi"));
  await user.type(screen.getByLabelText("İşe giriş tarihi"), "2026-06-01");
  await save();

  await waitFor(() => expect(screen.getByRole("checkbox")).not.toBeChecked());
  expect(screen.queryByText("Kaydedildi.")).toBeNull();
  expect(server.sent(PUT).at(-1)!.body).toMatchObject({ datesWereWrong: false, employee: { hireDate: "2026-06-01", terminationDate: null } });

  await user.click(screen.getByRole("checkbox"));
  await save();
  expect(await screen.findByText("Kaydedildi.")).toBeInTheDocument();
  expect(server.sent(PUT).at(-1)!.body).toMatchObject({ datesWereWrong: true, employee: { hireDate: "2026-06-01" } });
});

test("yeniden işe alma formu, açıkken yapılan düzeltmeyi ezmez", async () => {
  let current = left;
  const server = serverWith({
    "GET /firmalar/12/personel/5": () => ({ body: current }),
    [REHIRE]: ({ body }) =>
      (body as { version: string }).version === current.version
        ? { body: current }
        : problem(409, "Bu kart siz düzeltirken başkası tarafından değiştirildi.", { code: "record_changed", recordId: 5 }),
  });
  const { user } = renderApp("/app/f/12/personel/5/yeniden-ise-al");
  await user.type(await screen.findByLabelText("İşe giriş tarihi"), "2026-06-01");
  current = { ...left, version: "AAI=", employee: { ...left.employee, phone: "0555 000 00 01" } };
  const reads = server.sent("GET /firmalar/12/personel/5").length;
  // Bir dakika sonra sekmeye dönünce kart arkada yeniden okunur; form eski sürümle gitmeli ki sunucu farkı görsün.
  const clock = vi.spyOn(Date, "now").mockReturnValue(Date.now() + 60_000);
  act(() => window.dispatchEvent(new Event("visibilitychange")));
  await waitFor(() => expect(server.sent("GET /firmalar/12/personel/5").length).toBeGreaterThan(reads));
  clock.mockRestore();
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByRole("alert")).toHaveTextContent("başkası tarafından değiştirildi");
  expect(server.sent(REHIRE)[0]!.body).toMatchObject({ version: "AAE=" });
  await user.click(screen.getByRole("link", { name: "Kartı aç" }));
  expect(await screen.findByText("0555 000 00 01")).toBeInTheDocument();
});

test("ayrılış nedeni listeden seçilir; liste okunamazsa kayıtlı neden silinmeden kaydedilir", async () => {
  const PUT = "PUT /firmalar/12/personel/5";
  let codes: { status?: number; body?: unknown } = { body: { terminationReasons: [{ code: "03", name: "İstifa" }, { code: "10", name: "Ölüm" }], incentives: [] } };
  const server = serverWith({
    "GET /firmalar/12/personel/kodlar": () => codes,
    "GET /firmalar/12/personel/5": { body: { ...left, employee: { ...left.employee, terminationReason: null } } },
    [PUT]: { body: left },
  });
  const first = renderApp("/app/f/12/personel/5/duzelt");
  await first.user.selectOptions(await screen.findByLabelText("SGK ayrılış nedeni"), await screen.findByRole("option", { name: "03 - İstifa" }));
  await first.user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByText("Kaydedildi.");
  expect(within(screen.getByRole("region", { name: "Bilgiler" })).getByText("03 - İstifa")).toBeInTheDocument();
  expect(server.sent(PUT)[0]!.body).toMatchObject({ employee: { terminationDate: "2026-03-31", terminationReason: "03" } });
  first.unmount();

  codes = problem(500, "Beklenmeyen hata.");
  const broken = serverWith({ "GET /firmalar/12/personel/kodlar": codes, "GET /firmalar/12/personel/5": { body: left }, [PUT]: { body: left } });
  const second = renderApp("/app/f/12/personel/5/duzelt");
  expect(await screen.findByLabelText("SGK ayrılış nedeni")).toHaveValue("03");
  await second.user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByText("Kaydedildi.");
  expect(broken.sent(PUT)[0]!.body).toMatchObject({ employee: { terminationReason: "03" } });
});

test("nedeni yazılmamış dönem için yeniden işe almadan önce uyarılır", async () => {
  serverWith({ "GET /firmalar/12/personel/5": { body: { ...left, employee: { ...left.employee, terminationReason: null } } } });
  renderApp("/app/f/12/personel/5/yeniden-ise-al");

  expect(await screen.findByText(/SGK ayrılış nedeni yazılmamış/)).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "kartta" })).toHaveAttribute("href", "/app/f/12/personel/5/duzelt");
});

test("biten dönemin yalnız ayrılış nedeni düzeltilir; kart arada değiştiyse güncel karta dönülür", async () => {
  const FIX = "PUT /firmalar/12/personel/5/onceki-donemler/1/ayrilis-nedeni";
  const period = { hireDate: "2025-01-05", terminationDate: "2025-03-31", terminationReason: null, jobTitle: "Uzman", department: null, occupationCode: null, contractType: null, workType: null };
  const saved = (version: string, terminationReason: string | null): Employee => ({ ...ayse, version, pastEmployments: [{ id: 1, ...period, terminationReason }] });
  let current = saved("AAE=", null);
  const server = serverWith({
    "GET /firmalar/12/personel/5": () => ({ body: current }),
    [FIX]: ({ body }) => {
      const { version, terminationReason } = body as { version: string; terminationReason: string };
      if (version !== current.version) return problem(409, "Kart siz düzeltirken değiştirildi.", { code: "record_changed" });
      current = saved("AAM=", terminationReason);
      return { body: current };
    },
  });
  const { user } = renderApp("/app/f/12/personel/5");
  const open = async () => user.click(await screen.findByRole("button", { name: "Ayrılış nedenini düzelt: 5 Ocak 2025 - 31 Mart 2025" }));
  const choose = () => user.selectOptions(screen.getByLabelText("Yeni SGK ayrılış nedeni"), "03 - İstifa");
  const past = within(await screen.findByRole("region", { name: "Önceki çalışma dönemleri" }));

  await open();
  current = saved("AAI=", null);
  await choose();
  await user.click(past.getByRole("button", { name: "Kaydet" }));
  expect(await past.findByRole("alert")).toHaveTextContent("Kart siz düzeltirken değiştirildi.");
  await user.click(past.getByRole("button", { name: "Güncel karta dön" }));

  await open();
  await choose();
  await user.click(past.getByRole("button", { name: "Kaydet" }));
  await open();
  expect(past.getAllByText("03 - İstifa")).toHaveLength(2);
  expect(server.sent(FIX).map(({ body }) => body)).toEqual([
    { version: "AAE=", terminationReason: "03" }, { version: "AAI=", terminationReason: "03" },
  ]);
});

test("kartın öteki bölümleri durumunu söyler; basınca bölüm açılır, belgelere dönülür", async () => {
  const card = "/firmalar/12/personel/5";
  const week: WorkDay[] = (["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"] as const).map((day, index) => ({ day, kind: index < 5 ? "Work" : "WeeklyRest", minutes: index < 5 ? 540 : 0 }));
  serverWith({
    [`GET ${card}`]: { body: ayse },
    "GET /firmalar/12/belge-turleri": { body: [] },
    [`GET ${card}/belgeler`]: { body: [] },
    "GET /firmalar/12/izin-turleri": { body: [] },
    [`GET ${card}/izinler`]: { body: { requests: [], accounts: [{ start: "2026-01-05", end: null, available: 0, lacksOpening: false, entries: [] }] } },
    [`GET ${card}/calisma-duzeni`]: { body: [] },
    "GET /firmalar/12/calisma-duzeni": { body: [{ effectiveFrom: "2020-01-01", version: "d1", days: week }] },
    [`GET ${card}/ucretler`]: { body: { rehires: [], wages: [{ effectiveFrom: "2026-07-01", version: "u1", isCurrent: true, amount: 45_000, basis: "Net" }] } },
    [`GET ${card}/sigorta-durumu`]: { body: { rehires: [], statuses: [] } },
    [`GET ${card}/giris`]: { body: { state: "Open", email: "ayse@ornek.test", openedAtUtc: "2026-12-28T09:00:00Z" } },
    [`GET ${card}/icra`]: problem(400, "Olmadı."),
    [`GET ${card}/hesap-kurallari`]: { body: { applied: [], rules: [], rehires: [] } },
  });
  const { user, router } = renderApp("/app/f/12/personel/5");
  const parts = within(await screen.findByRole("region", { name: "Bölümler" }));

  expect(await parts.findByRole("link", { name: /^Kalan yıllık izin 0 gün\s*İlk hak: 5 Ocak 2027/ })).toBeInTheDocument();
  expect(await parts.findByRole("link", { name: /^Firmanın çalışma düzeni Pazartesi - Cuma: 9:00 saat/ })).toBeInTheDocument();
  expect(parts.getByRole("link", { name: "Sigorta ve vergi Girilmedi" })).toBeInTheDocument();
  expect(parts.getByRole("link", { name: "Çalışanın girişi Açık" })).toBeInTheDocument();
  expect(parts.getByRole("link", { name: "İcra Okunamadı" })).toBeInTheDocument();
  expect(parts.getByRole("link", { name: "Hesap kuralları Firmayla aynı" })).toBeInTheDocument();

  await user.click(parts.getByRole("link", { name: "Ücret Temmuz 2026 ayından beri" }));
  expect(await screen.findByText("Aylık 45.000,00 TL, net")).toBeInTheDocument();
  expect(router.state.location.search).toBe("?bolum=ucret");
  expect(screen.queryByRole("region", { name: "Belgeler" })).toBeNull();

  await user.click(parts.getByRole("link", { name: "Belgeler Belgelere dön" }));
  expect(await screen.findByRole("region", { name: "Belgeler" })).toBeInTheDocument();
});

test("boş bilgiler sayılır ve formda tamamlanır; ayrılış bilgisi çalışanda eksik sayılmaz", () => {
  expect(countBlanks(ayse.employee)).toBe(12);
  expect(countBlanks({ ...ayse.employee, terminationDate: "2026-03-31" })).toBe(13);
});

test.each([
  ["2026-12-28", "2026-12-30", "3. günü"], ["2024-03-01", "2026-12-30", "2 yıl 9 ay"], ["2025-12-30", "2026-12-30", "1 yıl"],
  ["2026-01-31", "2026-02-28", "29. günü"], ["2024-02-29", "2025-02-28", "1 yıl"], ["2026-11-15", "2026-12-14", "30. günü"],
  ["2026-11-15", "2026-12-15", "1 ay"], ["2027-01-05", "2026-12-30", "Başlangıç: 5 Ocak 2027"],
])("%s girişli kişinin %s günündeki süresi: %s", (hireDate, day, text) => expect(describeService(hireDate, day)).toBe(text));
