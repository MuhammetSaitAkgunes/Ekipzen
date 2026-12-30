import { useState } from "react";
import { createEmployee } from "../api/employees";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { Hero } from "../ui/Hero";
import { EmployeeForm } from "./EmployeeForm";

export function NewEmployeePage() {
  const { id: companyId } = useOpenCompany();
  // Formla birlikte doğar; bağlantı koptuğunda yinelenen gönderim aynı numarayı taşır.
  const [requestId] = useState(() => crypto.randomUUID());

  return (
    <>
      <Hero title="Personel ekle" back={{ to: paths.employees(companyId), text: "Personel" }} lead={<p>Ad, soyad ve işe giriş tarihi yeterli; kalanını sonra tamamlayabilirsiniz.</p>} />
      <EmployeeForm companyId={companyId} cancelTo={paths.employees(companyId)} save={(card) => createEmployee(companyId, requestId, card)} />
    </>
  );
}
