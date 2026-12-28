import { vi } from "vitest";
import type { Session, User } from "../api/session";

type Call = { method: string; path: string; body: unknown; token: string | null };
type Answer = { status?: number; body?: unknown };
type Handler = Answer | ((call: Call) => Answer | Promise<Answer>);

export const person = (id: string, extra: Partial<User> = {}): User => ({
  id, name: `Kişi ${id}`, email: `${id}@ornek.test`, twoFactorEnabled: true, twoFactorRequired: true, ...extra,
});

export const sessionOf = (user: User, no = 1): Session => ({
  accessToken: `erisim-${user.id}-${no}`, refreshToken: `yenileme-${user.id}-${no}`, user,
});

export const problem = (status: number, title: string, extra: object = {}): Answer => ({ status, body: { title, status, ...extra } });

const bodyOf = ({ body }: RequestInit): unknown => (typeof body === "string" ? JSON.parse(body) : (body ?? undefined));

/** Sunucunun yerini tutar. Anahtar: "GET /firmalar". Tanımsız istek testi düşürecek bir 500 alır. Yanıtın gövdesi `Blob` ise dosya döner. */
export function fakeServer(handlers: Record<string, Handler>) {
  const calls: Call[] = [];
  vi.stubGlobal("fetch", vi.fn(async (url: string, init: RequestInit = {}) => {
    const call: Call = {
      method: init.method ?? "GET",
      path: url.replace(/^\/api/, ""),
      body: bodyOf(init),
      token: new Headers(init.headers).get("Authorization")?.replace("Bearer ", "") ?? null,
    };
    calls.push(call);
    const handler = handlers[`${call.method} ${call.path}`] ?? problem(500, "Tanımsız istek");
    const { status = 200, body } = typeof handler === "function" ? await handler(call) : handler;
    if (body instanceof Blob) return new Response(await body.arrayBuffer(), { status, headers: { "Content-Type": body.type } });
    return new Response(body === undefined ? null : JSON.stringify(body), { status });
  }));
  return { calls, sent: (key: string) => calls.filter((call) => `${call.method} ${call.path}` === key) };
}
