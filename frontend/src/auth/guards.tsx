import { QueryClientProvider } from "@tanstack/react-query";
import { useState } from "react";
import { Navigate, Outlet, useLocation } from "react-router";
import { paths } from "../paths";
import { createQueryClient } from "../queryClient";
import type { LoginState } from "./LoginPage";
import { useSession } from "./useSession";

const useReturnState = (): LoginState => {
  const { pathname, search } = useLocation();
  return { from: pathname + search };
};

export function RequireSession() {
  const session = useSession();
  const state = useReturnState();
  if (!session) return <Navigate to={paths.login} state={state} replace />;
  return <PersonScope key={session.user.id} />;
}

/** Okunan veri kişiye aittir: tarayıcıda başka biri girince önbellek de ekranlar da sıfırdan başlar. */
function PersonScope() {
  const [queryClient] = useState(createQueryClient);
  return (
    <QueryClientProvider client={queryClient}>
      <Outlet />
    </QueryClientProvider>
  );
}

export function RequireTwoFactor() {
  const session = useSession();
  const state = useReturnState();
  // Bu bilgi olmadan saklanmış eski oturumda da kurulum istenir.
  if (!session?.user.twoFactorEnabled && session?.user.twoFactorRequired !== false) return <Navigate to={paths.twoFactorSetup} state={state} replace />;
  return <Outlet />;
}
