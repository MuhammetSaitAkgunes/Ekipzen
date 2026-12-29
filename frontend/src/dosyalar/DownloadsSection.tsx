import { useState } from "react";
import { roleLabels } from "../api/companies";
import { useFileDownloads, type FileDownload } from "../api/payrollFiles";
import { formatMonth } from "../puantaj/month";
import { formatMoment } from "../ui/dates";
import { Loaded } from "../ui/Loaded";
import { Pager } from "../ui/Pager";
import { Section } from "../ui/Section";

const kinds: Record<FileDownload["kind"], string> = { Employees: "Personel dosyası", Timesheet: "Puantaj dosyası" };

/** Dosyaları kimin ne zaman indirdiği; yalnız firma yetkilisinin sayfasındadır. */
export function DownloadsSection({ companyId }: { companyId: number }) {
  const [page, setPage] = useState(1);
  const downloads = useFileDownloads(companyId, page);
  return (
    <Section title="İndirme kaydı">
      <p className="ez-hint">Her indirmede buraya bir satır yazılır. Satırlar değiştirilemez ve silinemez; yalnız firma yetkilisi görür.</p>
      <Loaded query={downloads}>
        {({ items, total, pageSize }) => (total === 0
          ? <p className="ez-hint" role="status">Henüz indirilen dosya yok.</p>
          : (
            <>
              <div className="ez-table-wrap">
                <table className="ez-table ez-table--top">
                  <thead>
                    <tr>
                      <th scope="col">Ne zaman</th>
                      <th scope="col">İndiren</th>
                      <th scope="col">Dosya</th>
                    </tr>
                  </thead>
                  <tbody>{items.map((item) => <Row key={item.id} item={item} />)}</tbody>
                </table>
              </div>
              <Pager page={page} pages={Math.ceil(total / pageSize)} onPage={setPage}>{total} indirme</Pager>
            </>
          ))}
      </Loaded>
    </Section>
  );
}

const Row = ({ item }: { item: FileDownload }) => (
  <tr>
    <td>{formatMoment(item.downloadedAtUtc)}</td>
    <td>
      {item.name}, {roleLabels[item.role].toLocaleLowerCase("tr")}
      <div className="ez-hint">{item.email}</div>
    </td>
    <td>
      {kinds[item.kind]}, {formatMonth(item.month.slice(0, 7))}
      <div className="ez-hint">{item.format}, {item.rowCount} satır</div>
    </td>
  </tr>
);
