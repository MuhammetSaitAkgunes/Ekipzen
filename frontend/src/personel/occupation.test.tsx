import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import type { Employee, EmployeeCard, NamedCode } from "../api/employees";
import { startSession } from "../api/session";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { cardSections } from "./fields";

const LABEL = "SGK meslek kodu";
const UPDATE = "PUT /firmalar/12/personel/5";
const search = (text: string) => `GET /firmalar/12/personel/meslekler?${new URLSearchParams({ ara: text })}`;

// Kodlar ve meslekler uydurmadır.
const decorator: NamedCode = { code: "9901.02", name: "Sahne Dekorcusu" };
const lighting: NamedCode = { code: "9901.01", name: "Işık Şefi" };
const found = (items: NamedCode[], total = items.length) => ({ body: { items, total } });

const empty = Object.fromEntries(cardSections.flatMap((s) => s.fields).map((f) => [f.name, null])) as EmployeeCard;
const ayse = (occupationCode: string | null): Employee => ({
  id: 5, version: "AAE=", pastEmployments: [],
  employee: { ...empty, firstName: "Ayşe", lastName: "Yılmaz", hireDate: "2026-01-05", occupationCode },
});

const serverWith = (occupationCode: string | null, handlers: Parameters<typeof fakeServer>[0] = {}) =>
  fakeServer({
    "GET /firmalar": { body: [{ id: 12, name: "Defne A.Ş.", role: "Advisor", available: true }] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "Advisor" } },
    "GET /firmalar/12/personel/kodlar": { body: { terminationReasons: [], incentives: [] } },
    "GET /firmalar/12/personel/5": { body: ayse(occupationCode) },
    [UPDATE]: ({ body }) => ({ body: { ...ayse(null), employee: (body as { employee: EmployeeCard }).employee } }),
    [search("")]: found([lighting, decorator], 7000),
    [search("sahne")]: found([decorator]),
    [search(decorator.code)]: found([decorator]),
    [search(lighting.code)]: found([lighting]),
    ...handlers,
  });

const box = () => screen.findByRole("button", { name: new RegExp(`^${LABEL}`) });
const openPicker = async (user: ReturnType<typeof renderApp>["user"]) => {
  await user.click(await box());
  return within(await screen.findByRole("dialog", { name: "SGK meslek kodu seç" }));
};
const savedCode = async (user: ReturnType<typeof renderApp>["user"], server: ReturnType<typeof fakeServer>) => {
  await user.click(screen.getByRole("button", { name: "Kaydet" }));
  await screen.findByText("Kaydedildi.");
  return (server.sent(UPDATE)[0]!.body as { employee: EmployeeCard }).employee.occupationCode;
};

beforeEach(() => startSession(sessionOf(person("ayse"))));

test("meslek aranır, çift tıklayınca karta gelir; kayda yalnız kod gider, kartta adı da okunur", async () => {
  const server = serverWith(null);
  const { user } = renderApp("/app/f/12/personel/5/duzelt");
  expect(await box()).toHaveTextContent("Seçilmedi");
  const picker = await openPicker(user);
  expect(await picker.findByText("7000 meslekten ilk 2 tanesi görünüyor. Aramayı daraltın.")).toBeInTheDocument();

  await user.type(picker.getByLabelText("Meslek adı ya da kod"), "sahne");
  await picker.findByText("1 meslek bulundu.");
  await user.dblClick(picker.getByRole("option", { name: /Sahne Dekorcusu/ }));

  expect(screen.queryByRole("dialog")).toBeNull();
  await waitFor(async () => expect(await box()).toHaveTextContent("9901.02 - Sahne Dekorcusu"));
  expect(server.calls.filter(({ path }) => path.includes("meslekler?ara=s"))).toHaveLength(1);
  expect(await savedCode(user, server)).toBe("9901.02");
  expect(await screen.findByText("9901.02 - Sahne Dekorcusu")).toBeInTheDocument();
});

test("klavyeyle seçilir; Enter arkadaki kartı kaydetmez", async () => {
  const server = serverWith(null);
  const { user } = renderApp("/app/f/12/personel/5/duzelt");
  const picker = await openPicker(user);
  await picker.findByRole("option", { name: /Sahne Dekorcusu/ });
  await user.click(picker.getByLabelText("Meslek adı ya da kod"));

  await user.keyboard("{Enter}");
  expect(screen.getByRole("dialog")).toBeInTheDocument();
  await user.keyboard("{ArrowUp}{ArrowDown}{ArrowDown}{ArrowDown}{ArrowUp}{ArrowDown}");
  const marked = picker.getByRole("option", { selected: true });
  expect(marked).toHaveTextContent("Sahne Dekorcusu");
  expect(picker.getByRole("combobox")).toHaveAttribute("aria-activedescendant", marked.id);
  await user.keyboard("{Enter}");

  await waitFor(async () => expect(await box()).toHaveTextContent("9901.02"));
  expect(server.sent(UPDATE)).toHaveLength(0);
});

test("bir kez basılan satır Seç düğmesiyle alınır; Vazgeç ve yeni arama seçimi bırakır", async () => {
  serverWith("9901.01");
  const { user } = renderApp("/app/f/12/personel/5/duzelt");
  let picker = await openPicker(user);
  expect(picker.getByRole("button", { name: "Seç" })).toBeDisabled();
  await user.click(await picker.findByRole("option", { name: /Sahne Dekorcusu/ }));
  await user.click(picker.getByRole("button", { name: "Vazgeç" }));
  expect(await box()).toHaveTextContent("9901.01 - Işık Şefi");

  picker = await openPicker(user);
  await user.click(await picker.findByRole("option", { name: /Sahne Dekorcusu/ }));
  await user.type(picker.getByLabelText("Meslek adı ya da kod"), "sahne");
  expect(picker.getByRole("button", { name: "Seç" })).toBeDisabled();
  await user.click(await picker.findByRole("option", { name: /Sahne Dekorcusu/ }));
  await user.click(picker.getByRole("button", { name: "Seç" }));

  await waitFor(async () => expect(await box()).toHaveTextContent("9901.02 - Sahne Dekorcusu"));
});

test("seçim kaldırılır ve kayda boş gider", async () => {
  const server = serverWith("9901.02");
  const { user } = renderApp("/app/f/12/personel/5/duzelt");

  await user.click(await screen.findByRole("button", { name: `Seçimi kaldır: ${LABEL}` }));

  expect(await box()).toHaveTextContent("Seçilmedi");
  expect(screen.queryByRole("button", { name: /Seçimi kaldır/ })).toBeNull();
  expect(await savedCode(user, server)).toBeNull();
});

test("listede olmayan kod kartta kalır, silinmeden kaydedilir; tam yazılan yeni kod da seçilebilir", async () => {
  const server = serverWith("9999.99", { [search("9999.99")]: found([]), [search("999988")]: found([]), [search("9999.88")]: found([]) });
  const { user } = renderApp("/app/f/12/personel/5");
  expect(await screen.findByText("9999.99")).toBeInTheDocument();
  await user.click(screen.getByRole("link", { name: "Düzelt" }));
  expect(await box()).toHaveTextContent("9999.99");

  const picker = await openPicker(user);
  await user.type(picker.getByLabelText("Meslek adı ya da kod"), "999988");
  await user.dblClick(await picker.findByRole("option", { name: /9999\.88 Listede yok/ }));

  expect(await box()).toHaveTextContent("9999.88");
  expect(await savedCode(user, server)).toBe("9999.88");
});

test("liste okunamazsa kayıtlı kod silinmeden kaydedilir, pencere nedenini söyler", async () => {
  const broken = problem(400, "Okunamadı");
  const server = serverWith("9901.02", { [search("")]: broken, [search("9901.02")]: broken });
  const { user } = renderApp("/app/f/12/personel/5/duzelt");

  const picker = await openPicker(user);
  expect(await picker.findByText(/Meslek listesi okunamadı/)).toBeInTheDocument();
  await user.click(picker.getByRole("button", { name: "Vazgeç" }));

  expect(await box()).toHaveTextContent("9901.02");
  expect(await savedCode(user, server)).toBe("9901.02");
});

test("sunucunun reddettiği kodun hatası kutunun altında görünür ve kutu odaklanır", async () => {
  serverWith("9901.02", {
    [UPDATE]: problem(400, "Bilgiler geçersiz.", { errors: { "Employee.OccupationCode": ["SGK meslek kodu 2411.05 biçiminde yazılmalı."] } }),
  });
  const { user } = renderApp("/app/f/12/personel/5/duzelt");
  await box();
  await user.click(screen.getByRole("button", { name: "Kaydet" }));

  expect(await screen.findByRole("alert")).toHaveTextContent("2411.05 biçiminde");
  await waitFor(async () => expect(await box()).toHaveFocus());
});
