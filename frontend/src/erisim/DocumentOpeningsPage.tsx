import { useState } from "react";
import { Link, useSearchParams } from "react-router";
import { roleLabels } from "../api/companies";
import { canReadOpenings, useDocumentOpenings, type DocumentOpening } from "../api/documentOpenings";
import { useDocumentCategories, type DocumentCategory } from "../api/documents";
import { useEmployee } from "../api/employees";
import { findType } from "../belgeler/DetailFields";
import { useOpenCompany } from "../firma/CompanyFrame";
import { parseId, paths } from "../paths";
import { ButtonLink } from "../ui/Button";
import { formatDay, formatMoment } from "../ui/dates";
import { Empty } from "../ui/Empty";
import { Hero } from "../ui/Hero";
import { Loaded } from "../ui/Loaded";
import { Pager } from "../ui/Pager";

/** Özlük belgelerini kimin ne zaman açtığı. Personelin sayfasından gelince yalnız onunkiler (`?personel=5`). */
export function DocumentOpeningsPage() {
  const { id: companyId, role } = useOpenCompany();
  const employeeId = parseId(useSearchParams()[0].get("personel") ?? "");
  const canRead = canReadOpenings(role);
  return (
    <>
      <Hero
        title="Belge erişim kaydı"
        lead={canRead ? undefined : <p>Bu kaydı yalnız firmanın yetkilisi görür.</p>}
        help={canRead && <p>Bir belge her açıldığında ya da indirildiğinde buraya bir satır yazılır. Satırlar değiştirilemez ve silinemez.</p>}
      />
      {canRead && employeeId !== null && <Filter companyId={companyId} employeeId={employeeId} />}
      {canRead && <Openings key={employeeId} companyId={companyId} employeeId={employeeId} />}
    </>
  );
}

function Filter({ companyId, employeeId }: { companyId: number; employeeId: number }) {
  const card = useEmployee(companyId, employeeId).data?.employee;
  return (
    <div className="ez-actions">
      <p>{card ? `Yalnız ${card.firstName} ${card.lastName} adlı personelin belgeleri gösteriliyor.` : "Yalnız seçilen personelin belgeleri gösteriliyor."}</p>
      <ButtonLink variant="soft" to={paths.documentOpenings(companyId)}>Bütün personeli göster</ButtonLink>
    </div>
  );
}

function Openings({ companyId, employeeId }: { companyId: number; employeeId: number | null }) {
  const [page, setPage] = useState(1);
  const openings = useDocumentOpenings(companyId, employeeId, page);
  const categories = useDocumentCategories(companyId);
  return (
    <Loaded query={categories}>
      {(types) => (
        <Loaded query={openings}>
          {({ items, total, pageSize }) => (total === 0
            ? <div role="status"><Empty title="Henüz açılan belge yok" /></div>
            : (
              <>
                <div className="ez-table-wrap">
                  <table className="ez-table ez-table--top ez-table--stack">
                    <thead>
                      <tr>
                        <th scope="col">Ne zaman</th>
                        <th scope="col">Açan</th>
                        <th scope="col">Personel</th>
                        <th scope="col">Belge</th>
                      </tr>
                    </thead>
                    <tbody>{items.map((item) => <Row key={item.id} companyId={companyId} item={item} categories={types} />)}</tbody>
                  </table>
                </div>
                <Pager page={page} pages={Math.ceil(total / pageSize)} onPage={setPage}>{total} açılış</Pager>
              </>
            ))}
        </Loaded>
      )}
    </Loaded>
  );
}

type RowProps = { companyId: number; item: DocumentOpening; categories: DocumentCategory[] };

const Row = ({ companyId, item, categories }: RowProps) => (
  <tr>
    <td>{formatMoment(item.openedAtUtc)}</td>
    <td data-label="Açan">
      {item.role === "Employee" ? "Kendisi" : `${item.name}, ${roleLabels[item.role].toLocaleLowerCase("tr")}`}
      <div className="ez-meta">{item.email}</div>
    </td>
    <td data-label="Personel"><Link to={paths.employee(companyId, item.employeeId)}>{item.firstName} {item.lastName}</Link></td>
    <td data-label="Belge">
      {findType(categories, item.type)?.name ?? "Belge"}
      <div className="ez-meta">{formatDay(item.addedAtUtc)} tarihinde {item.isSubmission ? "çalışan gönderdi" : "yüklendi"}</div>
    </td>
  </tr>
);
