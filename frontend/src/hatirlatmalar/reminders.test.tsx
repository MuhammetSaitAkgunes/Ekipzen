import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import type { ReminderSettings } from "../api/reminderSettings";
import type { Reminder } from "../api/reminders";
import { startSession } from "../api/session";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { renderApp } from "../test/renderApp";

const ADDRESS = "/app/hatirlatmalar";

const automatic: Reminder = { remindedAtUtc: "2026-12-29T03:00:00Z", remindedBy: null, recipients: 2, emailsSent: 2, emailsFailed: 0, hasWhatsApp: false };
const settings: ReminderSettings = {
  muted: [],
  companies: [
    { id: 7, name: "Çınar Ltd.", available: true, hasRecipient: true, muted: ["PayrollApproval"], mutedByOthers: [{ category: "MonthClosing", advisorName: "Zeynep Ak" }] },
    { id: 12, name: "Defne A.Ş.", available: true, hasRecipient: true, muted: [], mutedByOthers: [] },
  ],
  historyDays: 30,
  history: [
    { companyId: 7, companyName: "Çınar Ltd.", categories: [], isToCompany: true, reminder: { ...automatic, remindedAtUtc: "2026-12-29T09:00:00Z", remindedBy: "Mehmet Kaya", recipients: 0, emailsSent: 0, hasWhatsApp: true } },
    { companyId: 7, companyName: "Çınar Ltd.", categories: ["MonthClosing", "MissingDocuments"], isToCompany: true, reminder: automatic },
    { companyId: 12, companyName: "Defne A.Ş.", categories: ["PayrollApproval"], isToCompany: false, reminder: { ...automatic, recipients: 1, emailsSent: 0, emailsFailed: 1 } },
  ],
};

const general = () => within(screen.getByRole("region", { name: "Bütün firmalarım" }));
const byCompany = () => within(screen.getByRole("region", { name: "Firma firma" }));

beforeEach(() => startSession(sessionOf(person("mehmet"))));

test("dört tür açık başlar; kapatılan bütün firmalarda kapanır, geri açılınca firmanın kendi istisnası kalır", async () => {
  const { sent } = fakeServer({ "GET /hatirlatmalar": { body: settings }, "PUT /hatirlatmalar/secim": { status: 204 } });
  const { user } = renderApp(ADDRESS);
  await screen.findByRole("heading", { name: "Bütün firmalarım" });
  expect(general().getAllByRole("checkbox").map((box) => [box.closest("label")!.textContent, (box as HTMLInputElement).checked]))
    .toEqual([["Ay kapanışı", true], ["Belge süresi", true], ["Eksik belge", true], ["Bordro onayı", true]]);
  expect(general().getByRole("checkbox", { name: "Belge süresi" })).toHaveAccessibleDescription(/30 gün kala, 7 gün kala ve tarih geçince/);

  await user.click(general().getByRole("checkbox", { name: "Bordro onayı" }));

  await waitFor(() => expect(general().getByRole("checkbox", { name: "Bordro onayı" })).not.toBeChecked());
  expect(byCompany().getAllByText("Bütün firmalarda kapalı")).toHaveLength(2);
  expect(byCompany().queryByRole("checkbox", { name: "Defne A.Ş.: Bordro onayı" })).toBeNull();

  await user.click(general().getByRole("checkbox", { name: "Bordro onayı" }));

  expect(await byCompany().findByRole("checkbox", { name: "Çınar Ltd.: Bordro onayı" })).not.toBeChecked();
  expect(byCompany().getByRole("checkbox", { name: "Defne A.Ş.: Bordro onayı" })).toBeChecked();
  expect(sent("PUT /hatirlatmalar/secim").map(({ body }) => body)).toEqual([
    { category: "PayrollApproval", isOn: false }, { category: "PayrollApproval", isOn: true },
  ]);
});

test("tek firmada kapatılan yalnız orada kapanır; öteki müşavirin kapattığı adıyla yazar", async () => {
  const { sent } = fakeServer({ "GET /hatirlatmalar": { body: settings }, "PUT /firmalar/12/hatirlatma/secim": { status: 204 } });
  const { user } = renderApp(ADDRESS);

  await user.click(await screen.findByRole("checkbox", { name: "Defne A.Ş.: Eksik belge" }));

  await waitFor(() => expect(screen.getByRole("checkbox", { name: "Defne A.Ş.: Eksik belge" })).not.toBeChecked());
  expect(screen.getByRole("checkbox", { name: "Çınar Ltd.: Eksik belge" })).toBeChecked();
  expect(general().getByRole("checkbox", { name: "Eksik belge" })).toBeChecked();
  expect(sent("PUT /firmalar/12/hatirlatma/secim").map(({ body }) => body)).toEqual([{ category: "MissingDocuments", isOn: false }]);
  const cell = screen.getByRole("checkbox", { name: "Çınar Ltd.: Ay kapanışı" }).closest("td")!;
  expect(cell).toHaveTextContent("Zeynep Ak kapattı, firmaya gitmiyor.");
});

test("kaydedilemeyen seçim ekranda değişmiş görünmez", async () => {
  fakeServer({ "GET /hatirlatmalar": { body: settings }, "PUT /hatirlatmalar/secim": problem(500, "Internal") });
  const { user } = renderApp(ADDRESS);
  await screen.findByRole("heading", { name: "Bütün firmalarım" });

  await user.click(general().getByRole("checkbox", { name: "Ay kapanışı" }));

  expect(await screen.findByRole("alert")).toBeInTheDocument();
  expect(general().getByRole("checkbox", { name: "Ay kapanışı" })).toBeChecked();
});

test("arka arkaya basılanların hepsi sırayla kaydedilir, kaydedilemeyen eski haline döner ve hatası kaybolmaz", async () => {
  let answerFirst!: (answer: ReturnType<typeof problem>) => void;
  const first = new Promise<ReturnType<typeof problem>>((resolve) => { answerFirst = resolve; });
  let call = 0;
  const { sent } = fakeServer({
    "GET /hatirlatmalar": { body: settings },
    "PUT /hatirlatmalar/secim": () => (++call === 1 ? first : { status: 204 }),
  });
  const { user } = renderApp(ADDRESS);
  await screen.findByRole("heading", { name: "Bütün firmalarım" });
  const box = (name: string) => general().getByRole("checkbox", { name });

  await user.click(box("Ay kapanışı"));
  await user.click(box("Eksik belge"));
  await user.click(box("Belge süresi"));
  await user.click(box("Belge süresi"));

  expect(["Ay kapanışı", "Eksik belge", "Belge süresi"].map((name) => (box(name) as HTMLInputElement).checked)).toEqual([false, false, true]);
  expect(sent("PUT /hatirlatmalar/secim")).toHaveLength(1);

  answerFirst(problem(500, "Internal"));

  await waitFor(() => expect(sent("PUT /hatirlatmalar/secim").map(({ body }) => body)).toEqual([
    { category: "MonthClosing", isOn: false }, { category: "MissingDocuments", isOn: false },
    { category: "DocumentExpiry", isOn: false }, { category: "DocumentExpiry", isOn: true },
  ]));
  await waitFor(() => expect(box("Ay kapanışı")).toBeChecked());
  expect(box("Eksik belge")).not.toBeChecked();
  expect(screen.getByRole("alert")).toBeInTheDocument();
});

test("girişini yapmış yetkilisi olmayan firmanın satırı e-posta gitmeyeceğini yazar", async () => {
  fakeServer({ "GET /hatirlatmalar": { body: { ...settings, companies: [settings.companies[0]!, { ...settings.companies[1]!, hasRecipient: false }] } } });
  renderApp(ADDRESS);

  expect((await screen.findByRole("checkbox", { name: "Defne A.Ş.: Eksik belge" })).closest("tr")).toHaveTextContent("Girişini yapmış yetkili yok, firmaya e-posta gitmez.");
  expect(screen.getAllByText(/firmaya e-posta gitmez/)).toHaveLength(1);
});

test("geçmiş neyin ne zaman, kime ve hangi sonuçla gittiğini yazar", async () => {
  fakeServer({ "GET /hatirlatmalar": { body: settings } });
  renderApp(ADDRESS);

  const history = within(await screen.findByRole("region", { name: "Giden hatırlatmalar" }));
  expect(history.getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent))).toEqual([
    ["29 Aralık 2026 12:00", "Çınar Ltd.", "Elle, Mehmet Kaya", "WhatsApp mesajı hazırlandı"],
    ["29 Aralık 2026 06:00", "Çınar Ltd.", "Ay kapanışı, Eksik belge", "e-posta 2 yetkiliye gönderildi"],
    ["29 Aralık 2026 06:00", "Defne A.Ş.", "Bordro onayı", "e-posta: gönderilemedi (size)"],
  ]);
});

test("okunamayan firmada seçim yapılamaz, ötekiler çalışır; hiç giden yoksa söylenir", async () => {
  fakeServer({ "GET /hatirlatmalar": { body: { ...settings, history: [], companies: [{ ...settings.companies[0]!, available: false }, settings.companies[1]!] } } });
  renderApp(ADDRESS);

  expect(await screen.findByRole("checkbox", { name: "Çınar Ltd.: Eksik belge" })).toBeDisabled();
  expect(screen.getByRole("checkbox", { name: "Defne A.Ş.: Eksik belge" })).toBeEnabled();
  expect(screen.getByText(/Şu an okunamayan firmalar: Çınar Ltd\./)).toBeInTheDocument();
  expect(screen.getByText("Son 30 günde giden hatırlatma yok.")).toBeInTheDocument();
});

test("müşavir olmayana seçim gösterilmez", async () => {
  fakeServer({ "GET /hatirlatmalar": { body: { ...settings, companies: [], history: [] } } });
  renderApp(ADDRESS);

  expect(await screen.findByRole("heading", { name: "Müşaviri olduğunuz firma yok" })).toBeInTheDocument();
  expect(screen.queryByRole("checkbox")).toBeNull();
});
