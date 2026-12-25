import { useMutation, useQueryClient } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { reloadGarnishments, reorderGarnishments, type Garnishment, type GarnishmentCard, type GarnishmentStatus } from "../api/garnishments";
import { downloadDocument, type EmployeeDocument, type Folder } from "../api/documents";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { FormError, useSubmit } from "../ui/form";
import { formatMoney } from "../ui/money";
import { openFile } from "../ui/openFile";
import { deductionTypes, formatRate, statuses } from "./fields";

/** @property letters Personelin icra yazıları, geri çekilenler dahil; okunamadıysa boştur. */
type Props = { folder: Folder; garnishments: Garnishment[]; letters: EmployeeDocument[] | undefined; onEdit: (garnishment: Garnishment) => void };

const tones: Record<GarnishmentStatus, "success" | "warning" | "neutral"> = { Open: "success", Suspended: "warning", Closed: "neutral" };

export function GarnishmentList({ folder, garnishments, letters, onEdit }: Props) {
  const queryClient = useQueryClient();
  const queue = garnishments.filter(({ garnishment }) => garnishment.status !== "Closed").map(({ id }) => id);

  // Sıra bu arada değişmişse sunucu reddeder; her durumda güncel sıra gösterilir.
  const reorder = useMutation({
    mutationFn: (wanted: number[]) => reorderGarnishments(folder, queue, wanted),
    onSettled: () => reloadGarnishments(queryClient, folder),
    networkMode: "always",
  });
  const move = (id: number, to: number) => {
    if (!reorder.isPending) reorder.mutate(queue.filter((other) => other !== id).toSpliced(to, 0, id));
  };

  if (garnishments.length === 0) return <p className="ez-hint">Kayıtlı icra dosyası yok.</p>;

  return (
    <>
      {queue.length > 1 && <p className="ez-hint">Kesinti sırası yukarıdan aşağıyadır.</p>}
      {reorder.error && <p className="ez-form-error" role="alert">{reorder.error.message}</p>}
      <ul className="ez-files">
        {garnishments.map((item) => (
          <Row key={item.id} item={item} place={queue.indexOf(item.id)} last={queue.length - 1} onMove={move} onEdit={onEdit}>
            <Letter folder={folder} item={item} letters={letters} />
          </Row>
        ))}
      </ul>
    </>
  );
}

/** @property place Kesinti sırasındaki yeri, sıfırdan başlar; kapanan dosyada -1. */
type RowProps = { item: Garnishment; place: number; last: number; onMove: (id: number, to: number) => void; onEdit: (item: Garnishment) => void; children: ReactNode };

function Row({ item, place, last, onMove, onEdit, children }: RowProps) {
  const { fileNumber, office, status, closedOn } = item.garnishment;
  return (
    <li>
      <div className="ez-head">
        <h3>{office}, {fileNumber}</h3>
        {place >= 0 && <Badge>{place + 1}. sıra</Badge>}
        <Badge tone={tones[status]}>{statuses[status]}{closedOn && `: ${formatDate(closedOn)}`}</Badge>
        <div className="ez-head__actions">
          {place > 0 && <Button variant="secondary" aria-label={`Yukarı al: ${fileNumber}`} onClick={() => onMove(item.id, place - 1)}>Yukarı al</Button>}
          {place >= 0 && place < last && <Button variant="secondary" aria-label={`Aşağı al: ${fileNumber}`} onClick={() => onMove(item.id, place + 1)}>Aşağı al</Button>}
          <Button variant="secondary" aria-label={`Düzelt: ${fileNumber}`} onClick={() => onEdit(item)}>Düzelt</Button>
        </div>
      </div>
      <Details card={item.garnishment}>{children}</Details>
    </li>
  );
}

/** Arşivdeki yazı. Silinmediği için geri çekilen yazının bağı da görünür, ama dosyası açılmaz. */
function Letter({ folder, item: { garnishment }, letters }: { folder: Folder; item: Garnishment; letters: EmployeeDocument[] | undefined }) {
  const letter = letters?.find(({ id }) => id === garnishment.documentId);
  const open = useSubmit(() => openFile(() => downloadDocument(folder, letter!.id), letter!.fileName));

  if (garnishment.documentId === null) return <span className="ez-missing">Yüklenmedi</span>;
  if (!letter) return "Arşivde";
  if (letter.withdrawal) return <span className="ez-missing">Geri çekilmiş</span>;
  if (letter.unreadable) return <span className="ez-missing">Okunamıyor</span>;
  return (
    <>
      <button type="button" className="ez-link" aria-label={`Yazıyı aç: ${garnishment.fileNumber}`} disabled={open.busy} onClick={() => void open.submit()}>
        {open.busy ? "Açılıyor…" : letter.fileName}
      </button>
      <FormError error={open.error} />
    </>
  );
}

function Details({ card, children }: { card: GarnishmentCard; children: ReactNode }) {
  const rows = [
    ["Tebliğ tarihi", formatDate(card.servedOn)],
    ["Kesinti türü", deductionTypes[card.deductionType]],
    ["Borç tutarı", card.debtAmount !== null && formatMoney(card.debtAmount)],
    ["Kesinti oranı", card.rate && formatRate(card.rate)],
    ["Aylık sabit kesinti", card.monthlyAmount !== null && formatMoney(card.monthlyAmount)],
    ["Alacaklı", card.creditor],
  ] as const;

  return (
    <dl className="ez-grid">
      {rows.map(([label, value]) => (
        <div key={label}>
          <dt>{label}</dt>
          <dd>{value || <span className="ez-missing">Girilmedi</span>}</dd>
        </div>
      ))}
      <div>
        <dt>İcra yazısı</dt>
        <dd>{children}</dd>
      </div>
    </dl>
  );
}
