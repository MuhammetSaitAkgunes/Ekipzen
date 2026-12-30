import { useQueryClient } from "@tanstack/react-query";
import { useRef, useState } from "react";
import { Link } from "react-router";
import type { DocumentCategory } from "../api/documents";
import { finishErasures, reloadRetention, useErasures, useUnfinishedErasures, type Erasure } from "../api/retention";
import { paths } from "../paths";
import { Badge } from "../ui/Badge";
import { formatMoment } from "../ui/dates";
import { FocusArea } from "../ui/FocusArea";
import { FormError, useSubmit } from "../ui/form";
import { Loaded } from "../ui/Loaded";
import { Pager } from "../ui/Pager";
import { RetryNotice } from "../ui/RetryNotice";
import { Section } from "../ui/Section";
import { personName, typeName } from "./labels";
import { showTop } from "./showTop";

type Props = { companyId: number; categories: DocumentCategory[] };

/** Neyin, kimin onayıyla, ne zaman silindiği. Dosyası diskte kalan varsa kaldırılması buradan yeniden denenir. */
export function ErasuresSection({ companyId, categories }: Props) {
  const [page, setPage] = useState(1);
  const erasures = useErasures(companyId, page);
  const area = useRef<HTMLDivElement>(null);
  return (
    <Section title="Silinenler" help={<p>Bu kayıt değiştirilemez ve silinemez. Belgenin adı ve içeriği kayıtta yoktur.</p>}>
      <Unfinished companyId={companyId} />
      <FocusArea ref={area}>
        <Loaded query={erasures}>
          {({ items, total, pageSize }) => (total === 0
            ? <p role="status">Henüz silinen belge yok.</p>
            : (
              <>
                <div className="ez-table-wrap">
                  <table className="ez-table ez-table--top ez-table--stack">
                    <thead>
                      <tr><th scope="col">Ne zaman</th><th scope="col">Belge</th><th scope="col">Personel</th><th scope="col">Onaylayan</th></tr>
                    </thead>
                    <tbody>{items.map((item) => <Row key={item.id} companyId={companyId} item={item} type={typeName(categories, item.type)} />)}</tbody>
                  </table>
                </div>
                <Pager page={page} pages={Math.ceil(total / pageSize)} onPage={(next) => { setPage(next); showTop(area); }}>{total} belge</Pager>
              </>
            ))}
        </Loaded>
      </FocusArea>
    </Section>
  );
}

const Row = ({ companyId, item, type }: { companyId: number; item: Erasure; type: string }) => (
  <tr>
    <td>{formatMoment(item.approvedAtUtc)}</td>
    <td data-label="Belge">
      {type}
      {item.isSubmission && <div className="ez-meta">Çalışanın gönderdiği</div>}
      {item.fileRemovedAtUtc === null && <div><Badge tone="warning">Dosyası diskte bekliyor</Badge></div>}
    </td>
    <td data-label="Personel"><Link to={paths.employee(companyId, item.employeeId)}>{personName(item)}</Link></td>
    <td data-label="Onaylayan">{item.approvedByName}<div className="ez-meta">{item.approvedByEmail}</div></td>
  </tr>
);

function Unfinished({ companyId }: { companyId: number }) {
  const queryClient = useQueryClient();
  const unfinished = useUnfinishedErasures(companyId);
  const { busy, error, submit } = useSubmit(async () => {
    await finishErasures(companyId);
    await reloadRetention(queryClient, companyId);
  });
  if (!unfinished.data?.total) return null;
  return (
    <>
      <RetryNotice busy={busy} onRetry={() => void submit()}>
        <p>Silinen {unfinished.data.total} belgenin dosyası diskten henüz kaldırılamadı. Belge hiçbir yerden açılmaz.</p>
      </RetryNotice>
      <FormError error={error} />
    </>
  );
}
