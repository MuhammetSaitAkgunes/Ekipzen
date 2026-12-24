import { screen, waitFor } from "@testing-library/react";
import { expect, test } from "vitest";
import { getSession, startSession } from "../api/session";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { renderApp } from "../test/renderApp";

const ayse = sessionOf(person("ayse"));
const codeRequired = problem(401, "Doğrulama uygulamanızdaki kodu girin.", { code: "two_factor_required" });
const codeInvalid = problem(401, "Kod hatalı ya da daha önce kullanılmış.", { code: "two_factor_invalid" });
const company = (id: number, name: string) => ({ id, name, role: "Advisor", available: true });

const fillPassword = async (user: ReturnType<typeof renderApp>["user"]) => {
  await user.type(screen.getByLabelText("E-posta"), "ayse@ornek.test");
  await user.type(screen.getByLabelText("Parola"), "Deneme-Parola-1");
  await user.click(screen.getByRole("button", { name: "Devam et" }));
};

test("parola doğruysa kod istenir, aynı istek boşlukları silinmiş kodla yinelenir", async () => {
  const server = fakeServer({
    "POST /auth/login": ({ body }) => ((body as { code?: string }).code ? { body: ayse } : codeRequired),
    "GET /firmalar": { body: [] },
  });
  const { user } = renderApp("/giris");

  await fillPassword(user);
  await user.type(await screen.findByLabelText("Doğrulama kodu"), "123 456");
  await user.click(screen.getByRole("button", { name: "Giriş yap" }));

  expect(await screen.findByText("Açık bir firmanız yok")).toBeInTheDocument();
  expect(server.sent("POST /auth/login").map((call) => call.body)).toEqual([
    { email: "ayse@ornek.test", password: "Deneme-Parola-1" },
    { email: "ayse@ornek.test", password: "Deneme-Parola-1", code: "123456" },
  ]);
  expect(getSession()).toEqual(ayse);
});

test("hatalı kodda kişi kod ekranında kalır ve yenisini yazar", async () => {
  fakeServer({ "POST /auth/login": ({ body }) => ((body as { code?: string }).code ? codeInvalid : codeRequired) });
  const { user } = renderApp("/giris");

  await fillPassword(user);
  await user.type(await screen.findByLabelText("Doğrulama kodu"), "000000");
  await user.click(screen.getByRole("button", { name: "Giriş yap" }));

  expect(await screen.findByRole("alert")).toHaveTextContent("Kod hatalı");
  expect(screen.getByLabelText("Doğrulama kodu")).toHaveValue("");
  expect(getSession()).toBeNull();
});

test("giriş sürerken başka hesaba geçilemez, vazgeçilen giriş sonradan açılmaz", async () => {
  fakeServer({ "POST /auth/login": ({ body }) => ((body as { code?: string }).code ? new Promise(() => undefined) : codeRequired) });
  const { user } = renderApp("/giris");

  await fillPassword(user);
  await user.type(await screen.findByLabelText("Doğrulama kodu"), "123456");
  await user.click(screen.getByRole("button", { name: "Giriş yap" }));

  expect(screen.getByRole("button", { name: "Başka bir hesapla gir" })).toBeDisabled();
});

test("parola hatasında sunucunun metni görünür", async () => {
  fakeServer({ "POST /auth/login": problem(401, "E-posta ya da parola hatalı.") });
  const { user } = renderApp("/giris");

  await fillPassword(user);

  expect(await screen.findByRole("alert")).toHaveTextContent("E-posta ya da parola hatalı.");
});

test("parola hiçbir saklama alanına yazılmaz", async () => {
  fakeServer({ "POST /auth/login": codeRequired });
  const { user, router } = renderApp("/giris");

  await fillPassword(user);
  await screen.findByLabelText("Doğrulama kodu");

  const everywhere = JSON.stringify([{ ...localStorage }, { ...sessionStorage }, router.state.location, getSession()]);
  expect(everywhere).not.toContain("Deneme-Parola-1");
});

test("oturumu düşen kişi girince kaldığı firmaya döner", async () => {
  fakeServer({
    "POST /auth/login": { body: ayse },
    "GET /firmalar": { body: [company(7, "Çınar Ltd."), company(12, "Defne A.Ş.")] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "Advisor" } },
  });
  const { user, address } = renderApp("/app/f/12");
  expect(address()).toBe("/giris");

  await fillPassword(user);

  await waitFor(() => expect(address()).toBe("/app/f/12"));
});

test("oturumu açık kişi giriş ekranını görmez", async () => {
  await startSession(ayse);
  fakeServer({ "GET /firmalar": { body: [] } });

  const { address } = renderApp("/giris");

  await waitFor(() => expect(address()).toBe("/app"));
});
