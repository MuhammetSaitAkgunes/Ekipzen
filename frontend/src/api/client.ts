import { getSession, loadSession, replaceSession, type Session, type User } from "./session";

export type AuthResponse = { accessToken: string; refreshToken: string; user: User };

type Problem = { title?: string; code?: string; recordId?: number; errors?: Record<string, string[]> };
/** `body` bir `FormData` ise dosyasıyla birlikte olduğu gibi, değilse JSON olarak gider. */
type RequestOptions = { method?: "GET" | "POST" | "PUT" | "DELETE"; body?: unknown; signal?: AbortSignal };

const RENEWAL_LOCK = "ekipzen-renewal";
const RENEWAL_TIMEOUT_MS = 30_000;

export class ApiError extends Error {
  readonly status: number;
  readonly code: string | undefined;
  /** Çakışılan kayıt (409); ekran ona bağlantı verir. */
  readonly recordId: number | undefined;
  /** Alan adına göre hatalar; adlar sunucudaki gibidir (`Password`). */
  readonly fields: Record<string, string[]>;

  constructor(status: number, message: string, problem: Problem = {}) {
    super(message);
    this.status = status;
    this.code = problem.code;
    this.recordId = problem.recordId;
    this.fields = problem.errors ?? {};
  }
}

/** İstek sunucuda tamamlanmış olabilir: yanıt gelmedi ya da işin ortasında hata oldu. */
export const isOutcomeUnknown = (error: ApiError) => error.status === 0 || error.status >= 500;

export const toSession = ({ accessToken, refreshToken, user }: AuthResponse): Session => ({
  accessToken,
  refreshToken,
  user,
});

const unreachable = (error: unknown) =>
  error instanceof Error && error.name === "AbortError"
    ? error
    : new ApiError(0, "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip yeniden deneyin.");

const send = async (path: string, { method = "GET", body, signal }: RequestOptions, accessToken?: string) => {
  const headers = new Headers();
  const form = body instanceof FormData;
  // Dosyalı formun türünü, içindeki ayraçla birlikte tarayıcı yazar.
  if (body !== undefined && !form) headers.set("Content-Type", "application/json");
  if (accessToken) headers.set("Authorization", `Bearer ${accessToken}`);
  try {
    return await fetch(`/api${path}`, { method, headers, body: form ? body : JSON.stringify(body), signal });
  } catch (error) {
    throw unreachable(error);
  }
};

const fallbackMessages: Record<number, string> = {
  413: "Dosya çok büyük.",
  429: "Çok fazla deneme yapıldı. Bir dakika bekleyip yeniden deneyin.",
};

const fallbackMessage = (status: number) =>
  fallbackMessages[status] ?? `İşlem tamamlanamadı (${status}). Biraz sonra yeniden deneyin.`;

/** Biçimi bozuk değerde sunucu alan adı yerine gövdedeki yeri ve çerçevenin İngilizce metnini yazar. */
const isUnreadable = ({ errors = {} }: Problem) => Object.keys(errors).some((field) => field.startsWith("$"));

const toError = async (response: Response) => {
  const problem: Problem = await response.json().catch(() => ({}));
  if (isUnreadable(problem)) {
    return new ApiError(response.status, "Girilen değerlerden biri okunamadı. Tarihleri ve numaraları kontrol edip yeniden deneyin.");
  }
  // 5xx gövdesindeki başlık çerçevenin İngilizce metni olabilir; 503'ünki bizimdir.
  const title = response.status === 503 || response.status < 500 ? problem.title : undefined;
  return new ApiError(response.status, title ?? fallbackMessage(response.status), problem);
};

const readAnswer = async <T>(response: Response) => {
  if (!response.ok) throw await toError(response);
  return (response.status === 204 ? undefined : await response.json()) as T;
};

/**
 * Bütün sekmelerde aynı anda tek yenileme yapılır: yenileme token'ı bir kez kullanılır, ikinci
 * kullanım oturumu kapatır. Sırada bekleyen sekme, öncekinin getirdiği oturumla döner.
 *
 * Oturum yalnız sunucu reddederse silinir; ulaşılamayan sunucu kişiyi dışarı atmaz. Sunucu yenileyip
 * yanıtı gelmezse elde kullanılmış token kalır: sonraki yenileme reddedilir, bütün sekmeler girişe düşer.
 */
const renewSession = (used: Session): Promise<Session | null> =>
  navigator.locks.request(RENEWAL_LOCK, async () => {
    const stored = await loadSession();
    if (stored?.user.id !== used.user.id) return null;
    if (stored.accessToken !== used.accessToken) return stored;

    const response = await send("/auth/refresh", {
      method: "POST",
      body: { refreshToken: stored.refreshToken },
      signal: AbortSignal.timeout(RENEWAL_TIMEOUT_MS),
    });
    if (response.status === 401) {
      await replaceSession(stored.refreshToken, null);
      return null;
    }

    const next = toSession(await readAnswer<AuthResponse>(response));
    await replaceSession(stored.refreshToken, next);
    return getSession()?.accessToken === next.accessToken ? next : null;
  });

/** Oturum istemeyen kimlik uçları. */
export const anonymousPost = async <T>(path: string, body: unknown) =>
  readAnswer<T>(await send(path, { method: "POST", body }));

/** Oturumla istek. Süresi dolan erişim token'ı yenilenir ve istek bir kez yinelenir. */
const sendWithSession = async (path: string, options: RequestOptions) => {
  let session = getSession();
  if (!session) throw new ApiError(401, "Oturum sona erdi, yeniden giriş yapın.");

  let response = await send(path, options, session.accessToken);
  if (response.status === 401) {
    session = await renewSession(session);
    if (session) {
      response = await send(path, options, session.accessToken);
      if (response.status === 401) await replaceSession(session.refreshToken, null);
    }
  }
  if (response.ok) return response;

  const error = await toError(response);
  if (session && error.code === "two_factor_setup_required") {
    await replaceSession(session.refreshToken, {
      ...session,
      user: { ...session.user, twoFactorEnabled: false, twoFactorRequired: true },
    });
  }
  throw error;
};

export const apiFetch = async <T>(path: string, options: RequestOptions = {}) =>
  readAnswer<T>(await sendWithSession(path, options));

/** Sunucunun dosyaya verdiği ad. */
const fileNameOf = (response: Response) =>
  decodeURIComponent(/filename\*=UTF-8''([^;]+)/i.exec(response.headers.get("Content-Disposition") ?? "")?.[1] ?? "");

/** Dosya indirir, adı sunucunun verdiği addır. Bağlantıyla açılamaz: erişim token'ı istek başlığındadır, adrese yazılmaz. */
export const apiDownload = async (path: string, options: RequestOptions = {}) => {
  const response = await sendWithSession(path, options);
  try {
    return new File([await response.arrayBuffer()], fileNameOf(response), { type: response.headers.get("Content-Type") ?? "" });
  } catch (error) {
    throw unreachable(error);
  }
};
