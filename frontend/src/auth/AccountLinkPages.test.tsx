import { screen, waitFor } from "@testing-library/react";
import { expect, test } from "vitest";
import { getSession, startSession } from "../api/session";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { renderApp } from "../test/renderApp";

const link = (page: string) => `/${page}#email=ayse%2Bis%40ornek.test&token=a%2Bb%2F%3D`;
const newcomer = person("ayse", { email: "ayse+is@ornek.test", twoFactorEnabled: false });

const setPassword = async (user: ReturnType<typeof renderApp>["user"], button: string, repeat = "Deneme-Parola-1") => {
  await user.type(screen.getByLabelText("Yeni parola"), "Deneme-Parola-1");
  await user.type(screen.getByLabelText("Yeni parola (tekrar)"), repeat);
  await user.click(screen.getByRole("button", { name: button }));
};

test.each(["davet", "parola-sifirla"])("%s bağlantısındaki token okunduktan sonra adresten silinir", async (page) => {
  fakeServer({});
  const { router } = renderApp(link(page));

  expect(screen.getByLabelText("E-posta")).toHaveValue("ayse+is@ornek.test");
  await waitFor(() => expect(router.state.location).toMatchObject({ pathname: `/${page}`, hash: "", search: "" }));
  expect(router.state.historyAction).toBe("REPLACE");
});

test("davetle parola belirleyen kişi girer ve kuruluma gelir", async () => {
  const server = fakeServer({ "POST /auth/accept-invite": { status: 204 }, "POST /auth/login": { body: sessionOf(newcomer) } });
  const { user } = renderApp(link("davet"));

  await setPassword(user, "Parolayı belirle");

  expect(await screen.findByRole("heading", { name: "İki adımlı girişi kurun" })).toBeInTheDocument();
  expect(server.sent("POST /auth/accept-invite")[0]?.body).toEqual({
    email: "ayse+is@ornek.test", token: "a+b/=", password: "Deneme-Parola-1",
  });
});

test("davet kabul edilip giriş yapılamazsa kişi giriş ekranına yönlenir", async () => {
  fakeServer({ "POST /auth/accept-invite": { status: 204 }, "POST /auth/login": { status: 500 } });
  const { user } = renderApp(link("davet"));

  await setPassword(user, "Parolayı belirle");

  expect(await screen.findByRole("status")).toHaveTextContent("Parolanız belirlendi");
});

test("tarayıcıda başkasının oturumu varken davet açılırsa o oturum kapanır", async () => {
  await startSession(sessionOf(person("mehmet")));
  const server = fakeServer({
    "POST /auth/accept-invite": { status: 204 }, "POST /auth/login": { body: sessionOf(newcomer) }, "POST /auth/logout": { status: 204 },
  });
  const { user } = renderApp(link("davet"));

  await setPassword(user, "Parolayı belirle");

  await waitFor(() => expect(server.sent("POST /auth/logout")).toMatchObject([{ body: { refreshToken: "yenileme-mehmet-1" } }]));
  expect(getSession()?.user.id).toBe("ayse");
});

test("parolalar farklıysa istek gitmez", async () => {
  const server = fakeServer({});
  const { user } = renderApp(link("davet"));

  await setPassword(user, "Parolayı belirle", "Baska-Parola-1");

  expect(await screen.findByRole("alert")).toHaveTextContent("Parolalar aynı değil.");
  expect(server.calls).toHaveLength(0);
});

test("parola kuralı kutunun altında, bağlantı hatası formda görünür", async () => {
  fakeServer({
    "POST /auth/accept-invite": problem(400, "Doğrulama hatası.", {
      errors: { Password: ["Parolada en az bir rakam olmalı."], Token: ["Davet bağlantısı geçersiz ya da süresi dolmuş."] },
    }),
  });
  const { user } = renderApp(link("davet"));

  await setPassword(user, "Parolayı belirle");

  await waitFor(() => expect(screen.getByLabelText("Yeni parola")).toHaveAccessibleDescription(/en az bir rakam/));
  expect(screen.getByText("Davet bağlantısı geçersiz ya da süresi dolmuş.")).toBeInTheDocument();
});

test("token taşımayan davet adresi ne yapılacağını söyler", () => {
  fakeServer({});
  renderApp("/davet");

  expect(screen.getByRole("heading", { name: "Davet bağlantısı okunamadı" })).toBeInTheDocument();
});

test("parolasını yenileyen kişinin tarayıcıdaki oturumu silinir", async () => {
  await startSession(sessionOf({ ...newcomer, twoFactorEnabled: true }));
  const server = fakeServer({ "POST /auth/reset-password": { status: 204 } });
  const { user } = renderApp(link("parola-sifirla"));

  await setPassword(user, "Parolayı yenile");

  expect(await screen.findByRole("heading", { name: "Parolanız yenilendi" })).toBeInTheDocument();
  expect(server.calls[0]?.body).toEqual({ email: "ayse+is@ornek.test", token: "a+b/=", newPassword: "Deneme-Parola-1" });
  expect(getSession()).toBeNull();
});

test("başkasının açık oturumu parola yenilemeden etkilenmez", async () => {
  const mehmet = sessionOf(person("mehmet"));
  await startSession(mehmet);
  fakeServer({ "POST /auth/reset-password": { status: 204 } });
  const { user } = renderApp(link("parola-sifirla"));

  await setPassword(user, "Parolayı yenile");
  await screen.findByRole("heading", { name: "Parolanız yenilendi" });

  expect(getSession()).toEqual(mehmet);
});

test("unutulan parola isteği hesabın var olduğunu söylemez, beklemeyi açıklar", async () => {
  const server = fakeServer({ "POST /auth/forgot-password": { status: 204 } });
  const { user } = renderApp("/parolami-unuttum");

  await user.type(screen.getByLabelText("E-posta"), "ayse@ornek.test");
  await user.click(screen.getByRole("button", { name: "Bağlantı gönder" }));

  expect(await screen.findByRole("status")).toHaveTextContent(
    "Hesabınız varsa birkaç dakika içinde bağlantı gelir. Beş dakika içinde yeniden istemek yeni e-posta göndermez.",
  );
  expect(server.calls[0]?.body).toEqual({ email: "ayse@ornek.test" });
});
