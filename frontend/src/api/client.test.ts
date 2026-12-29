import { beforeEach, expect, test, vi } from "vitest";
import { fakeServer, person, problem, sessionOf } from "../test/server";
import { ApiError, apiDownload, apiFetch } from "./client";
import { clearSession, getSession, startSession } from "./session";

const ayse = person("ayse");
const first = sessionOf(ayse, 1);
const second = sessionOf(ayse, 2);

/** Yalnız verilen erişim token'ını tanıyan uç. */
const onlyFor = (accessToken: string) => ({ token }: { token: string | null }) =>
  token === accessToken ? { body: { tamam: true } } : problem(401, "Yetkisiz");

/** Yenileme token'ını sunucu gibi bir kez kabul eder; ikinci kullanım oturumu kapatır. */
const singleUseRefresh = () => {
  let live: string | null = first.refreshToken;
  return ({ body }: { body: unknown }) => {
    const accepted = live === (body as { refreshToken: string }).refreshToken;
    live = accepted ? second.refreshToken : null;
    return accepted ? { body: second } : problem(401, "Oturum sona erdi");
  };
};

beforeEach(() => startSession(first));

test("istek erişim token'ını taşır", async () => {
  const { calls } = fakeServer({ "GET /me": { body: ayse } });

  expect(await apiFetch("/me")).toEqual(ayse);
  expect(calls).toMatchObject([{ path: "/me", token: first.accessToken }]);
});

test("hata yanıtının başlığı, kodu ve alanları okunur", async () => {
  fakeServer({ "GET /me": problem(400, "Doğrulama hatası.", { code: "bir_kod", errors: { Password: ["Kısa."] } }) });

  const error = await apiFetch("/me").catch((cause: unknown) => cause);

  expect(error).toBeInstanceOf(ApiError);
  expect(error).toMatchObject({ status: 400, message: "Doğrulama hatası.", code: "bir_kod", fields: { Password: ["Kısa."] } });
});

test("gövdesiz 429 anlaşılır bir metin olur", async () => {
  fakeServer({ "GET /me": { status: 429 } });

  await expect(apiFetch("/me")).rejects.toThrow("Bir dakika bekleyip");
});

test("süresi dolan erişim token'ı yenilenir, istek yinelenir", async () => {
  const server = fakeServer({ "GET /me": onlyFor(second.accessToken), "POST /auth/refresh": { body: second } });

  await expect(apiFetch("/me")).resolves.toEqual({ tamam: true });
  expect(getSession()).toEqual(second);
  expect(server.sent("POST /auth/refresh")).toMatchObject([{ body: { refreshToken: first.refreshToken }, token: null }]);
});

test("aynı sekmede aynı anda düşen istekler tek yenileme yapar", async () => {
  const server = fakeServer({ "GET /me": onlyFor(second.accessToken), "POST /auth/refresh": singleUseRefresh() });

  await Promise.all([apiFetch("/me"), apiFetch("/me"), apiFetch("/me")]);

  expect(server.sent("POST /auth/refresh")).toHaveLength(1);
  expect(getSession()).toEqual(second);
});

test("iki sekme aynı anda yenilemek isterse tek yenileme yapılır, ikisi de sürer", async () => {
  const server = fakeServer({ "GET /me": onlyFor(second.accessToken), "POST /auth/refresh": singleUseRefresh() });
  vi.resetModules();
  const otherTab = { ...(await import("./client")), ...(await import("./session")) };
  await otherTab.loadSession();

  await expect(Promise.all([apiFetch("/me"), otherTab.apiFetch("/me")])).resolves.toHaveLength(2);

  expect(server.sent("POST /auth/refresh")).toHaveLength(1);
  expect(getSession()).toEqual(second);
  expect(otherTab.getSession()).toEqual(second);
});

test("sunucu yenilemeyi reddederse oturum silinir", async () => {
  fakeServer({ "GET /me": problem(401, "Yetkisiz"), "POST /auth/refresh": problem(401, "Oturum sona erdi") });

  await expect(apiFetch("/me")).rejects.toMatchObject({ status: 401 });
  expect(getSession()).toBeNull();
});

test("yeni token da reddedilirse oturum silinir, sonsuz yenileme olmaz", async () => {
  const server = fakeServer({ "GET /me": problem(401, "Yetkisiz"), "POST /auth/refresh": { body: second } });

  await expect(apiFetch("/me")).rejects.toMatchObject({ status: 401 });
  expect(getSession()).toBeNull();
  expect(server.sent("POST /auth/refresh")).toHaveLength(1);
});

test.each([
  ["bağlantı koparsa", () => { throw new TypeError("Failed to fetch"); }],
  ["sunucu hata verirse", () => ({ status: 500 })],
  ["istek sınırına takılırsa", () => ({ status: 429 })],
])("yenilemede %s oturum silinmez", async (_, refresh) => {
  fakeServer({ "GET /me": problem(401, "Yetkisiz"), "POST /auth/refresh": refresh });

  await expect(apiFetch("/me")).rejects.toBeInstanceOf(ApiError);
  expect(getSession()).toEqual(first);
});

test("yenileme sürerken çıkış yapılırsa oturum geri gelmez", async () => {
  fakeServer({
    "GET /me": problem(401, "Yetkisiz"),
    "POST /auth/refresh": async () => {
      await clearSession();
      return { body: second };
    },
  });

  await expect(apiFetch("/me")).rejects.toMatchObject({ status: 401 });
  expect(getSession()).toBeNull();
});

test("bu sırada başka biri girdiyse istek onun adına yinelenmez", async () => {
  const mehmet = sessionOf(person("mehmet"));
  const server = fakeServer({
    "GET /me": async () => {
      await startSession(mehmet);
      return problem(401, "Yetkisiz");
    },
  });

  await expect(apiFetch("/me")).rejects.toMatchObject({ status: 401 });
  expect(server.calls).toHaveLength(1);
  expect(getSession()).toEqual(mehmet);
});

test("sunucu kurulum isterse oturum kurulmamış sayılır", async () => {
  fakeServer({ "GET /firmalar": problem(403, "Kurulum gerekli", { code: "two_factor_setup_required" }) });

  await expect(apiFetch("/firmalar")).rejects.toMatchObject({ status: 403 });
  expect(getSession()?.user.twoFactorEnabled).toBe(false);
});

test("dosyalı form olduğu gibi gider, türünü tarayıcı yazar", async () => {
  const server = fakeServer({ "POST /yukle": onlyFor(second.accessToken), "POST /auth/refresh": { body: second } });
  const form = new FormData();
  form.set("dosya", new File(["icerik"], "deneme.pdf"));

  await apiFetch("/yukle", { method: "POST", body: form });

  const uploads = server.sent("POST /yukle");
  expect(uploads.map((call) => call.body)).toEqual([form, form]);
  const headers = vi.mocked(fetch).mock.calls.map(([, init]) => new Headers(init?.headers).get("Content-Type"));
  expect(headers).toEqual([null, "application/json", null]);
});

test("dosya oturumla iner, süresi dolan token yenilenir", async () => {
  const file = new Blob(["icerik"], { type: "application/pdf" });
  fakeServer({
    "GET /dosya": ({ token }) => (token === second.accessToken ? { body: file } : problem(401, "Yetkisiz")),
    "POST /auth/refresh": { body: second },
  });

  const downloaded = await apiDownload("/dosya");

  expect(downloaded.type).toBe("application/pdf");
  expect(downloaded.size).toBe(file.size);
});

test("dosyanın adı sunucunun verdiği addır", async () => {
  vi.stubGlobal("fetch", async () => new Response("icerik", {
    headers: { "Content-Disposition": "attachment; filename=\"defne-_.xls\"; filename*=UTF-8''defne-%C5%9F.xls" },
  }));

  expect((await apiDownload("/dosya")).name).toBe("defne-ş.xls");
});

test("inmeyen dosyada sunucunun açıklaması okunur", async () => {
  fakeServer({ "GET /dosya": problem(404, "Belge bulunamadı.") });

  await expect(apiDownload("/dosya")).rejects.toMatchObject({ status: 404, message: "Belge bulunamadı." });
});

test("yarıda kesilen indirme, ulaşılamayan sunucu sayılır", async () => {
  const cut = new ReadableStream({ start: (stream) => stream.error(new TypeError("network error")) });
  vi.stubGlobal("fetch", async () => new Response(cut));

  await expect(apiDownload("/dosya")).rejects.toMatchObject({ status: 0 });
});
