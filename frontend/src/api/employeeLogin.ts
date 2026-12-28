import { useQuery, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { Folder } from "./documents";

/** `Ended`: kişi ayrıldığı ya da yeniden işe alındığı için kendiliğinden kapandı. */
export type EmployeeLogin = { state: "None" | "Open" | "Ended"; email: string | null; openedAtUtc: string | null };

const root = ({ companyId, employeeId }: Folder) => `/firmalar/${companyId}/personel/${employeeId}/giris`;
const loginKey = ({ companyId, employeeId }: Folder) => ["employee-login", companyId, employeeId];

export const useEmployeeLogin = (owner: Folder) =>
  useQuery({
    queryKey: loginKey(owner),
    queryFn: ({ signal }) => apiFetch<EmployeeLogin>(root(owner), { signal }),
  });

/** Aynı adresle yinelenince e-posta yeniden gider, ikinci giriş açılmaz. */
export const inviteEmployee = (owner: Folder, email: string) =>
  apiFetch<EmployeeLogin>(root(owner), { method: "POST", body: { email } });

export const closeEmployeeLogin = (owner: Folder) => apiFetch<EmployeeLogin>(`${root(owner)}/kapat`, { method: "POST" });

export const setEmployeeLogin = (client: QueryClient, owner: Folder, login: EmployeeLogin) => client.setQueryData(loginKey(owner), login);
