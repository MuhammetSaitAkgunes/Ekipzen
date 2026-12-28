import { useState } from "react";
import { Link } from "react-router";
import { rehireEmployee, type Employee } from "../api/employees";
import { paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { Message } from "../ui/Message";
import { EmployeeForm } from "./EmployeeForm";
import { OpenEmployee } from "./OpenEmployee";

export const RehirePage = () => (
  <OpenEmployee>{(employee, companyId) => <RehireForm employee={employee} companyId={companyId} />}</OpenEmployee>
);

function RehireForm({ employee, companyId }: { employee: Employee; companyId: number }) {
  // Form açılırken okunan kart ve numara tutulur: yanıtı gelmeyen gönderim aynısıyla yinelenir.
  const [opened] = useState(employee);
  const [requestId] = useState(() => crypto.randomUUID());
  const { firstName, lastName, hireDate, terminationDate, terminationReason } = opened.employee;
  const card = paths.employee(companyId, opened.id);

  if (!hireDate || !terminationDate) {
    return (
      <Message title={`${firstName} ${lastName} zaten çalışıyor`} actions={<ButtonLink to={card}>Kartı aç</ButtonLink>}>
        <p>Yalnız işten ayrılmış personel yeniden işe alınır.</p>
      </Message>
    );
  }

  return (
    <>
      <h1>{firstName} {lastName}: yeniden işe al</h1>
      <p className="ez-hint">
        {formatDate(hireDate)} - {formatDate(terminationDate)} dönemi iş bilgileriyle kartta saklanır. Aşağıya yeni işe giriş tarihini
        yazın; öteki bilgiler eski karttan geldi, değişeni düzeltin.
      </p>
      {!terminationReason && (
        <p className="ez-notice">
          Bu dönemin SGK ayrılış nedeni yazılmamış. Şimdi <Link to={paths.editEmployee(companyId, opened.id)}>kartta</Link> ya da
          sonra kişinin sayfasındaki önceki çalışma dönemlerinde yazabilirsiniz.
        </p>
      )}
      <EmployeeForm
        companyId={companyId}
        initial={{ ...opened.employee, hireDate: null, terminationDate: null, terminationReason: null }}
        cancelTo={card}
        save={(values) => rehireEmployee(companyId, opened, requestId, values)}
      />
    </>
  );
}
