import type { ReactNode } from "react";
import { useParams } from "react-router";
import { ApiError } from "../api/client";
import { useEmployee, type Employee } from "../api/employees";
import { useOpenCompany } from "../firma/CompanyFrame";
import { parseId, paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { Loaded } from "../ui/Loaded";
import { Message } from "../ui/Message";

type Props = { children: (employee: Employee, companyId: number) => ReactNode };

/** Adresteki personel; yoksa bunu söyler. */
export function OpenEmployee({ children }: Props) {
  const { id: companyId } = useOpenCompany();
  const id = parseId(useParams().employeeId);
  return id === null ? <Missing companyId={companyId} /> : <Card key={id} companyId={companyId} id={id}>{children}</Card>;
}

function Card({ companyId, id, children }: Props & { companyId: number; id: number }) {
  const employee = useEmployee(companyId, id);
  if (employee.error instanceof ApiError && employee.error.status === 404) return <Missing companyId={companyId} />;
  return <Loaded query={employee}>{(data) => children(data, companyId)}</Loaded>;
}

const Missing = ({ companyId }: { companyId: number }) => (
  <Message title="Personel bulunamadı" actions={<ButtonLink to={paths.employees(companyId)}>Personel listesi</ButtonLink>}>
    <p>Adres yanlış yazılmış ya da personel başka bir firmada kayıtlı olabilir.</p>
  </Message>
);
