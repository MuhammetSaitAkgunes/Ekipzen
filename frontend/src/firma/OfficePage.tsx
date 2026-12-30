import { useMemo, type ReactNode } from "react";
import { useCompanies } from "../api/companies";
import { officeMenu } from "./menu";
import { Shell } from "./Shell";

/** Tek firmaya bağlı olmayan sayfa. @param forAdvisor Yalnız müşavirin sayfası; menüsü firma listesi okunmadan da tamdır. */
export function OfficePage({ title, forAdvisor = false, children }: { title: string; forAdvisor?: boolean; children: ReactNode }) {
  const companies = useCompanies().data;
  const isAdvisor = forAdvisor || companies?.some(({ role }) => role === "Advisor") === true;
  const menu = useMemo(() => officeMenu(companies ?? [], isAdvisor), [companies, isAdvisor]);
  return <Shell title={title} menu={menu}>{children}</Shell>;
}
