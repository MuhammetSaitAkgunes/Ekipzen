import { useState } from "react";
import { Link } from "react-router";
import { rehireEmployee, type Employee } from "../api/employees";
import { paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { Avatar } from "../ui/Avatar";
import { Hero } from "../ui/Hero";
import { Message } from "../ui/Message";
import { Notice } from "../ui/Notice";
import { EmployeeForm } from "./EmployeeForm";
import { OpenEmployee } from "./OpenEmployee";

export const RehirePage = () => (
  <OpenEmployee>{(employee, companyId) => <RehireForm employee={employee} companyId={companyId} />}</OpenEmployee>
);

function RehireForm({ employee, companyId }: { employee: Employee; companyId: number }) {
  // Form açılırken okunan kart ve numara tutulur: yanıtı gelmeyen gönderim aynısıyla yinelenir.
  const [opened] = useState(employee);
  const [requestId] = useState(() => crypto.randomUUID());
  const { hireDate, terminationDate, terminationReason } = opened.employee;
  const name = `${opened.employee.firstName} ${opened.employee.lastName}`;
  const card = paths.employee(companyId, opened.id);

  if (!hireDate || !terminationDate) {
    return (
      <Message title={`${name} zaten çalışıyor`} actions={<ButtonLink to={card}>Kartı aç</ButtonLink>}>
        <p>Yalnız işten ayrılmış personel yeniden işe alınır.</p>
      </Message>
    );
  }

  return (
    <>
      <Hero
        title={name}
        kicker="Yeniden işe al"
        back={{ to: card, text: "Personel kartı" }}
        before={<Avatar name={name} look="large" />}
        lead={<p>{formatDate(hireDate)} - {formatDate(terminationDate)} dönemi iş bilgileriyle kartta saklanır. Yeni işe giriş tarihini yazın, değişeni düzeltin.</p>}
      />
      {!terminationReason && (
        <Notice tone="warning">
          <p>Bu dönemin SGK ayrılış nedeni yazılmamış. Şimdi <Link to={paths.editEmployee(companyId, opened.id)}>kartta</Link> ya da sonra önceki çalışma dönemlerinde yazabilirsiniz.</p>
        </Notice>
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
