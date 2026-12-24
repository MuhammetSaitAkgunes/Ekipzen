import { screen, waitFor } from "@testing-library/react";
import { beforeEach, expect, test } from "vitest";
import { getSession, startSession } from "../api/session";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { renderApp } from "../test/renderApp";

const before = sessionOf(person("ayse", { twoFactorEnabled: false }), 1);
const after = sessionOf(person("ayse"), 2);
const setup = { body: { sharedKey: "ABCDEFGHIJ", authenticatorUri: "otpauth://totp/Ekipzen:ayse?secret=ABCDEFGHIJ" } };

beforeEach(() => startSession(before));

const enable = async (user: ReturnType<typeof renderApp>["user"]) => {
  await user.click(screen.getByRole("button", { name: "Kurulumu başlat" }));
  await user.type(await screen.findByLabelText("Doğrulama kodu"), "123 456");
  await user.type(screen.getByLabelText("Parolanız"), "Deneme-Parola-1");
  await user.click(screen.getByRole("button", { name: "Kurulumu tamamla" }));
};

test("kurulumu yapmamış kişi hangi adresi açarsa açsın kuruluma gelir, firma isteği gitmez", async () => {
  const server = fakeServer({});
  const { address } = renderApp("/app/f/12");

  await waitFor(() => expect(address()).toBe("/app/iki-adimli-giris"));
  expect(server.calls).toHaveLength(0);
});

test("kurulum yeni oturumu yazar ve kişiyi gittiği firmaya götürür", async () => {
  const server = fakeServer({
    "POST /auth/two-factor/setup": setup,
    "POST /auth/two-factor/enable": { body: after },
    "GET /firmalar": { body: [] },
    "GET /firmalar/12": { body: { id: 12, name: "Defne A.Ş.", role: "Advisor" } },
  });
  const { user } = renderApp("/app/f/12");

  await enable(user);

  expect(await screen.findByText("Defne A.Ş.")).toBeInTheDocument();
  expect(server.sent("POST /auth/two-factor/enable")).toMatchObject([
    { body: { password: "Deneme-Parola-1", code: "123456" }, token: before.accessToken },
  ]);
  expect(getSession()).toEqual(after);
});

test("kare kod tarayıcıda çizilir, anahtar elle girmek için de yazılır", async () => {
  const server = fakeServer({ "POST /auth/two-factor/setup": setup });
  const { user } = renderApp("/app/iki-adimli-giris");

  await user.click(screen.getByRole("button", { name: "Kurulumu başlat" }));

  expect(await screen.findByRole("img", { name: /kare kod/ })).toBeInTheDocument();
  expect(screen.getByText("ABCD EFGH IJ")).toBeInTheDocument();
  expect(document.querySelector("img, iframe")).toBeNull();
  expect(server.calls).toHaveLength(1);
});

test("sayfayı açmak anahtarı değiştirmez; ikinci sekme ilkindeki kare kodu bozmaz", () => {
  const server = fakeServer({});
  renderApp("/app/iki-adimli-giris");

  expect(server.calls).toHaveLength(0);
});

test("hatalı kod ve parola kendi kutularının altında görünür", async () => {
  fakeServer({
    "POST /auth/two-factor/setup": setup,
    "POST /auth/two-factor/enable": problem(400, "Doğrulama hatası.", { errors: { Code: ["Kod hatalı."], Password: ["Parola hatalı."] } }),
  });
  const { user } = renderApp("/app/iki-adimli-giris");

  await enable(user);

  await waitFor(() => expect(screen.getByLabelText("Doğrulama kodu")).toHaveAccessibleDescription(/Kod hatalı/));
  expect(screen.getByLabelText("Parolanız")).toHaveAccessibleDescription(/Parola hatalı/);
});
