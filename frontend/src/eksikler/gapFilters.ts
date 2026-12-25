import type { AllGaps, CompanyGaps, EmployeeGaps } from "../api/documentGaps";

/** Boş süzgeç hepsini geçirir. */
export type GapFilters = {
  company: string;
  kind: "" | "eksik" | "suresi-dolmus";
  type: string;
  staff: "" | "calisan" | "ayrilan";
};

export type GapRow = { company: CompanyGaps; employee: EmployeeGaps };

/** Süzgece uyan belgeler kalır; uyan belgesi kalmayan personel listeden düşer. */
export const findRows = ({ companies }: AllGaps, filters: GapFilters): GapRow[] =>
  companies
    .filter((company) => matches(filters.company, String(company.id)))
    .flatMap((company) =>
      company.employees
        .filter((employee) => matches(filters.staff, employee.terminationDate ? "ayrilan" : "calisan"))
        .map((employee) => ({ company, employee: withMatching(employee, filters) }))
        .filter(({ employee }) => employee.missing.length + employee.expired.length > 0));

const matches = (wanted: string, value: string) => wanted === "" || wanted === value;

const withMatching = (employee: EmployeeGaps, { kind, type }: GapFilters): EmployeeGaps => ({
  ...employee,
  missing: matches(kind, "eksik") ? employee.missing.filter((code) => matches(type, code)) : [],
  expired: matches(kind, "suresi-dolmus") ? employee.expired.filter((document) => matches(type, document.type)) : [],
});
