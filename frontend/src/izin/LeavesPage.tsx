import { useState } from "react";
import { Link } from "react-router";
import { useCompanyLeaves, useLeaveBalances, useLeaveTypes, useWorkPatterns, type LeaveStatus } from "../api/leaves";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { Avatar } from "../ui/Avatar";
import { Badge } from "../ui/Badge";
import { ButtonLink } from "../ui/Button";
import { SelectField } from "../ui/Field";
import { formatDate } from "../ui/dates";
import { Chip, Hero } from "../ui/Hero";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { Pager } from "../ui/Pager";
import { Section } from "../ui/Section";
import { formatDays, statuses } from "./fields";
import { LeaveRow } from "./LeaveRow";

/** Firmanın bütün izinleri ve bakiyeleri. İzin, personelin kendi sayfasından girilir; karar burada da verilir. */
export function LeavesPage() {
  const { id: companyId } = useOpenCompany();
  const patterns = useWorkPatterns({ companyId });
  const pending = useCompanyLeaves(companyId, "Pending", 1);
  return (
    <>
      <Hero
        title="İzinler"
        chips={pending.data && (pending.data.total > 0 ? <Chip icon="clock">{pending.data.total} izin karar bekliyor</Chip> : <Chip icon="check">Bekleyen izin yok</Chip>)}
        help={<p>İzin, personelin kendi kartından girilir; karar burada da verilir.</p>}
      />
      {patterns.data?.length === 0 && (
        <Notice tone="warning" actions={<ButtonLink variant="soft" to={paths.workPatterns(companyId)}>Çalışma düzenini gir</ButtonLink>}>
          <p>Yıllık izinlerin sayılabilmesi için önce çalışma düzeni girilmeli.</p>
        </Notice>
      )}
      <Requests companyId={companyId} />
      <Balances companyId={companyId} />
    </>
  );
}

function Requests({ companyId }: { companyId: number }) {
  const [status, setStatus] = useState<LeaveStatus | null>("Pending");
  const [page, setPage] = useState(1);
  const leaves = useCompanyLeaves(companyId, status, page);
  const types = useLeaveTypes(companyId);
  const choose = (next: string) => {
    setStatus((next || null) as LeaveStatus | null);
    setPage(1);
  };
  return (
    <Section title="Talepler">
      <SelectField label="Durum" value={status ?? ""} onChange={(event) => choose(event.target.value)}>
        <option value="">Hepsi</option>
        {Object.entries(statuses).map(([key, text]) => <option key={key} value={key}>{text}</option>)}
      </SelectField>
      <Loaded query={leaves}>
        {({ items, total, pageSize }) => (total === 0
          ? <p role="status">{status === "Pending" ? "Onay bekleyen izin yok." : "Bu durumda izin yok."}</p>
          : (
            <>
              <ul className="ez-items ez-items--open">
                {items.map(({ employeeId, firstName, lastName, request }) => (
                  <LeaveRow key={request.id} owner={{ companyId, employeeId }} request={request} types={types.data ?? []}>
                    <Link className="ez-link" to={paths.employee(companyId, employeeId)}>{firstName} {lastName}</Link>{" "}
                  </LeaveRow>
                ))}
              </ul>
              <Pager page={page} pages={Math.ceil(total / pageSize)} onPage={setPage}>{total} izin</Pager>
            </>
          ))}
      </Loaded>
    </Section>
  );
}

function Balances({ companyId }: { companyId: number }) {
  const [page, setPage] = useState(1);
  const balances = useLeaveBalances(companyId, page);
  return (
    <Section title="Yıllık izin bakiyeleri">
      <Loaded query={balances}>
        {({ items, total, pageSize }) => (total === 0
          ? <p>Çalışan personel yok.</p>
          : (
            <>
              <div className="ez-table-wrap">
                <table className="ez-table ez-table--stack">
                  <thead>
                    <tr>
                      <th scope="col">Ad soyad</th>
                      <th scope="col" className="ez-wide">İşe giriş</th>
                      <th scope="col">Kalan</th>
                      <th scope="col">Onay bekleyen</th>
                    </tr>
                  </thead>
                  <tbody>
                    {items.map(({ employeeId, firstName, lastName, hireDate, available, pendingDays, lacksOpening }) => (
                      <tr key={employeeId}>
                        <td>
                          <div className="ez-who">
                            <Avatar name={`${firstName} ${lastName}`} look="small" />
                            <div>
                              <Link to={paths.employee(companyId, employeeId, "izin")}>{firstName} {lastName}</Link>{" "}
                              {lacksOpening && <Badge tone="warning">Açılış girilmedi</Badge>}
                            </div>
                          </div>
                        </td>
                        <td className="ez-wide">{formatDate(hireDate)}</td>
                        <td data-label="Kalan">{formatDays(available)}</td>
                        <td data-label={pendingDays > 0 ? "Onay bekleyen" : undefined}>{pendingDays > 0 && formatDays(pendingDays)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <Pager page={page} pages={Math.ceil(total / pageSize)} onPage={setPage}>{total} personel</Pager>
            </>
          ))}
      </Loaded>
    </Section>
  );
}
