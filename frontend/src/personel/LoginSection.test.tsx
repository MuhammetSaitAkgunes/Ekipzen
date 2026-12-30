import { screen, within } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import type { Role } from "../api/companies";
import type { EmployeeLogin } from "../api/employeeLogin";
import { startSession } from "../api/session";
import { renderApp } from "../test/renderApp";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { cardSections } from "./fields";

const LOGIN = "/firmalar/12/personel/5/giris";
const closed: EmployeeLogin = { state: "None", email: null, openedAtUtc: null };
const open: EmployeeLogin = { state: "Open", email: "ayse@ornek.test", openedAtUtc: "2026-12-28T09:00:00Z" };

const openPage = async (role: Role, login: EmployeeLogin, handlers: Parameters<typeof fakeServer>[0] = {}) => {
  const empty = Object.fromEntries(cardSections.flatMap((s) => s.fields).map((f) => [f.name, null]));
  const server = fakeServer({
    "GET /firmalar": { body: [] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role } },
    "GET /firmalar/12/personel/5": { body: { id: 5, version: "s1", employee: { ...empty, firstName: "Ayşe", lastName: "Yılmaz", email: "ayse@ornek.test" }, pastEmployments: [] } },
    [`GET ${LOGIN}`]: { body: login },
    ...handlers,
  });
  const app = renderApp("/app/f/12/personel/5?bolum=giris");
  return { ...app, ...server, section: within(await screen.findByRole("region", { name: "Kendi girişi" })) };
};

beforeEach(() => startSession(sessionOf(person("yetkili"))));

test("yetkili karttaki adresle davet eder, sonra girişi kapatır", async () => {
  const { section, user, sent } = await openPage("CompanyAdmin", closed, {
    [`POST ${LOGIN}`]: { body: open },
    [`POST ${LOGIN}/kapat`]: { body: closed },
  });

  expect(await section.findByLabelText("Kişinin e-postası")).toHaveValue("ayse@ornek.test");
  await user.click(section.getByRole("button", { name: "Davet et" }));

  expect(await section.findByText("E-posta gönderildi.")).toBeInTheDocument();
  expect(section.getByText(/Açık: ayse@ornek.test, 28 Aralık 2026/)).toBeInTheDocument();
  expect(sent(`POST ${LOGIN}`)).toMatchObject([{ body: { email: "ayse@ornek.test" } }]);

  await user.click(section.getByRole("button", { name: "Girişi kapat" }));
  expect(await section.findByRole("button", { name: "Davet et" })).toBeInTheDocument();
  expect(section.queryByText("E-posta gönderildi.")).toBeNull();
});

test("müşavir girişin durumunu görür, düğmeleri görmez", async () => {
  const { section } = await openPage("Advisor", open);

  expect(await section.findByText(/Açık: ayse@ornek.test/)).toBeInTheDocument();
  expect(section.queryByRole("button")).toBeNull();
});

test("çakışma yazıyla görünür, adres yerinde kalır", async () => {
  const { section, user } = await openPage("CompanyAdmin", closed, { [`POST ${LOGIN}`]: problem(409, "Bu adres başka bir personelin girişinde.") });

  await user.click(await section.findByRole("button", { name: "Davet et" }));

  expect(await section.findByText("Bu adres başka bir personelin girişinde.")).toBeInTheDocument();
  expect(section.getByLabelText("Kişinin e-postası")).toHaveValue("ayse@ornek.test");
});
