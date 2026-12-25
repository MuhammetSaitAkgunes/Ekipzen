import { useState } from "react";
import { Link } from "react-router";
import { updateEmployee, type Employee, type EmployeeCard } from "../api/employees";
import { paths } from "../paths";
import { EmployeeForm } from "./EmployeeForm";
import { OpenEmployee } from "./OpenEmployee";

const datesOf = ({ hireDate, terminationDate }: EmployeeCard) => `${hireDate}/${terminationDate}`;

export const EditEmployeePage = () => (
  <OpenEmployee>{(employee, companyId) => <EditForm employee={employee} companyId={companyId} />}</OpenEmployee>
);

function EditForm({ employee, companyId }: { employee: Employee; companyId: number }) {
  // Form açılırken okunan sürüm tutulur: arkada tazelenen kart, başkasının değişikliğini görmeden ezdirirdi.
  const [opened] = useState(employee);
  // Sunucu soruncaya kadar boştur. Onay yalnız sorulan iki tarih içindir; tarih sonra değişirse sunucu yeniden sorar.
  const [question, setQuestion] = useState<{ dates: string; datesWereWrong: boolean }>();
  const { firstName, lastName } = opened.employee;
  const rehire = paths.rehireEmployee(companyId, opened.id);

  return (
    <>
      <h1>{firstName} {lastName}: düzelt</h1>
      {opened.employee.terminationDate && (
        <p className="ez-hint">
          Kişi geri döndüyse tarihleri burada değiştirmeyin, <Link to={rehire}>yeniden işe alın</Link>; önceki dönemi kartında kalır.
        </p>
      )}
      <EmployeeForm
        companyId={companyId}
        initial={opened.employee}
        cancelTo={paths.employee(companyId, opened.id)}
        save={(card) => updateEmployee(companyId, opened, card, question?.dates === datesOf(card) && question.datesWereWrong)}
        onError={({ code }, card) => {
          if (code === "erases_finished_employment") setQuestion({ dates: datesOf(card), datesWereWrong: false });
        }}
      >
        {question && (
          <div className="ez-panel" role="group" aria-label="Biten çalışma dönemi">
            <p>Kişi geri döndüyse buradan kaydetmeyin, <Link to={rehire}>yeniden işe alın</Link>.</p>
            <label className="ez-check">
              <input type="checkbox" checked={question.datesWereWrong} onChange={(event) => setQuestion({ ...question, datesWereWrong: event.target.checked })} />
              Kişi geri dönmedi, tarih yanlış yazılmıştı. Eski tarihler saklanmasın.
            </label>
          </div>
        )}
      </EmployeeForm>
    </>
  );
}
