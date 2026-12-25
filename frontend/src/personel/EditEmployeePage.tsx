import { useState } from "react";
import { updateEmployee, type Employee } from "../api/employees";
import { paths } from "../paths";
import { EmployeeForm } from "./EmployeeForm";
import { OpenEmployee } from "./OpenEmployee";

export const EditEmployeePage = () => (
  <OpenEmployee>{(employee, companyId) => <EditForm employee={employee} companyId={companyId} />}</OpenEmployee>
);

function EditForm({ employee, companyId }: { employee: Employee; companyId: number }) {
  // Form açılırken okunan sürüm tutulur: arkada tazelenen kart, başkasının değişikliğini görmeden ezdirirdi.
  const [opened] = useState(employee);
  const { firstName, lastName } = opened.employee;

  return (
    <>
      <h1>{firstName} {lastName}: düzelt</h1>
      <EmployeeForm companyId={companyId} initial={opened.employee} cancelTo={paths.employee(companyId, opened.id)} save={(card) => updateEmployee(companyId, opened, card)} />
    </>
  );
}
