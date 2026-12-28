import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";

/** Firmanın verisine giren roller ve yalnız kendi kaydına giren çalışan. */
export type Role = "Advisor" | "CompanyAdmin" | "Employee";
export type Company = { id: number; name: string; role: Role };

/** @property available `false` ise firmanın verisi şu an okunamıyor. */
export type CompanyListItem = Company & { available: boolean };

export const roleLabels: Record<Role, string> = {
  Advisor: "Mali müşavir",
  CompanyAdmin: "Firma yetkilisi",
  Employee: "Çalışan",
};

export const companiesKey = ["companies"];

export const useCompanies = () =>
  useQuery({
    queryKey: companiesKey,
    queryFn: ({ signal }) => apiFetch<CompanyListItem[]>("/firmalar", { signal }),
  });

export const useCompany = (id: number) =>
  useQuery({
    queryKey: ["company", id],
    queryFn: ({ signal }) => apiFetch<Company>(`/firmalar/${id}`, { signal }),
  });
