import { Link } from "react-router";
import { useEmployees, type EmployeeListItem, type EmployeePage, type EmployeeStatus } from "../api/employees";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { Badge } from "../ui/Badge";
import { ButtonLink } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { Field, SelectField } from "../ui/Field";
import { Loaded } from "../ui/Loaded";
import { Pager } from "../ui/Pager";
import { StatusBadge } from "./StatusBadge";
import { useEmployeeSearch } from "./useEmployeeSearch";

export function EmployeesPage() {
  const { id: companyId } = useOpenCompany();
  const { current, text, setText, partial, apply } = useEmployeeSearch();
  const employees = useEmployees(companyId, current);

  return (
    <>
      <div className="ez-head">
        <h1>Personel</h1>
        <div className="ez-head__actions">
          <ButtonLink variant="secondary" to={paths.importEmployees(companyId)}>Excel'den aktar</ButtonLink>
          <ButtonLink to={paths.newEmployee(companyId)}>Personel ekle</ButtonLink>
        </div>
      </div>
      <div role="search" className="ez-filters">
        <Field
          label="Ara"
          type="search"
          autoComplete="off"
          placeholder="Ad soyad ya da TC kimlik no"
          maxLength={100}
          hint={partial ? "TC ile aramak için 11 hanenin tamamını yazın." : undefined}
          value={text}
          onChange={(event) => setText(event.target.value)}
        />
        <SelectField label="Durum" value={current.status ?? ""} onChange={(event) => apply({ status: (event.target.value || null) as EmployeeStatus | null })}>
          <option value="">Hepsi</option>
          <option value="Active">Çalışanlar</option>
          <option value="Left">Ayrılanlar</option>
        </SelectField>
      </div>
      <Loaded query={employees}>
        {(page) => (page.total === 0
          ? <Nobody searching={current.search !== "" || current.status !== null} />
          : <Results companyId={companyId} page={page} onPage={(next) => apply({ page: next })} />)}
      </Loaded>
    </>
  );
}

const Nobody = ({ searching }: { searching: boolean }) => (
  <section className="ez-empty" role="status">
    <h2>{searching ? "Uyan personel yok" : "Henüz personel yok"}</h2>
    <p>{searching ? "Aramayı ya da durum seçimini değiştirin." : "İlk personeli eklediğinizde burada görünür."}</p>
  </section>
);

type ResultsProps = { companyId: number; page: EmployeePage; onPage: (page: number) => void };

function Results({ companyId, page: { items, total, page, pageSize }, onPage }: ResultsProps) {
  return (
    <>
      <div className="ez-table-wrap">
        <table className="ez-table">
          <thead>
            <tr>
              <th scope="col">Ad soyad</th>
              <th scope="col" className="ez-wide">Görev</th>
              <th scope="col" className="ez-wide">Bölüm</th>
              <th scope="col" className="ez-wide">İşe giriş</th>
              <th scope="col">Durum</th>
            </tr>
          </thead>
          <tbody>{items.map((employee) => <Row key={employee.id} companyId={companyId} employee={employee} />)}</tbody>
        </table>
      </div>
      <Pager page={page} pages={Math.ceil(total / pageSize)} onPage={onPage}>{total} personel</Pager>
    </>
  );
}

const Row = ({ companyId, employee }: { companyId: number; employee: EmployeeListItem }) => (
  <tr>
    <td>
      <Link to={paths.employee(companyId, employee.id)}>{employee.firstName} {employee.lastName}</Link>
      {!employee.hasNationalId && <Badge tone="warning">TC eksik</Badge>}
    </td>
    <td className="ez-wide">{employee.jobTitle}</td>
    <td className="ez-wide">{employee.department}</td>
    <td className="ez-wide">{formatDate(employee.hireDate)}</td>
    <td><StatusBadge terminationDate={employee.terminationDate} /></td>
  </tr>
);
