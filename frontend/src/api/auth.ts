import { anonymousPost, apiFetch, toSession, type AuthResponse } from "./client";
import { clearSession, continueSession, startSession } from "./session";

export type TwoFactorSetup = { sharedKey: string; authenticatorUri: string };

const endOnServer = async (refreshToken: string | undefined) => {
  if (!refreshToken) return;
  // Sunucuya ulaşılamasa da kişi bu tarayıcıdan çıkmış olur.
  await anonymousPost("/auth/logout", { refreshToken }).catch(() => undefined);
};

/** Kişinin bu tarayıcıdaki son isteğidir: açık bir oturum varsa onun yerine geçer. */
export const logIn = async (email: string, password: string, code?: string) => {
  const answer = await anonymousPost<AuthResponse>("/auth/login", { email, password, code });
  const previous = await startSession(toSession(answer));
  await endOnServer(previous?.refreshToken);
};

export const logOut = async () => endOnServer((await clearSession())?.refreshToken);

export const acceptInvite = (email: string, token: string, password: string) =>
  anonymousPost<void>("/auth/accept-invite", { email, token, password });

export const requestPasswordReset = (email: string) => anonymousPost<void>("/auth/forgot-password", { email });

export const resetPassword = (email: string, token: string, newPassword: string) =>
  anonymousPost<void>("/auth/reset-password", { email, token, newPassword });

/** Her çağrı yeni anahtar üretir, önceki kare kod geçersiz kalır. */
export const startTwoFactorSetup = () => apiFetch<TwoFactorSetup>("/auth/two-factor/setup", { method: "POST" });

/** Sunucu eski oturumu kapatır, yanıttaki yenisi onun yerine geçer. */
export const enableTwoFactor = async (password: string, code: string) => {
  const answer = await apiFetch<AuthResponse>("/auth/two-factor/enable", {
    method: "POST",
    body: { password, code },
  });
  const next = toSession(answer);
  // Yanıt yoldayken kişi öteki sekmeden çıkmış ya da yerine başkası girmiş olabilir.
  if (!(await continueSession(next))) await endOnServer(next.refreshToken);
};
