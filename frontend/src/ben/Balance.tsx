import type { MyLeaves } from "../api/me";
import { formatNumber } from "../hesap/labels";
import { formatDays } from "../izin/fields";
import { addYears, daysBetween, formatDate, today } from "../ui/dates";
import { Icon } from "../ui/Icon";

/** Bundan fazlası sayılmaz, yalnız sayı yazar. */
const MOST_DAYS = 40;

/** Çalışanın kalan yıllık izni; her daire bir gün, noktalı olanlar onay bekleyen isteğe ait. */
export function Balance({ leaves: { available, pendingDays, lacksOpening }, hireDate }: { leaves: MyLeaves; hireDate: string }) {
  return (
    <>
      <p>Kalan yıllık izin</p>
      <p className="ez-left"><b>{formatNumber(available)}</b> gün</p>
      <Days available={available} pending={pendingDays} />
      {pendingDays > 0 && <p className="ez-me__note"><Icon name="clock" /><span>{formatDays(pendingDays)} onay bekliyor, henüz düşülmedi</span></p>}
      {lacksOpening && <p className="ez-me__note"><Icon name="warning" /><span>Önceki yılların izni girilmemiş, gerçek sayı daha az olabilir</span></p>}
      {available === 0 && !lacksOpening && <FirstLeave hireDate={hireDate} />}
    </>
  );
}

function Days({ available, pending }: { available: number; pending: number }) {
  const total = Math.floor(available);
  if (total <= 0 || total > MOST_DAYS) return null;
  const free = Math.max(0, Math.floor(available - pending));
  return (
    <span className="ez-days" aria-hidden="true">
      {Array.from({ length: total }, (_, index) => <i key={index} className={index < free ? undefined : "is-wait"} />)}
    </span>
  );
}

/** Aynı işverende daha önce çalışmış kişinin hakkı daha erken doğar; o süre burada bilinmediği için "en geç" yazar. */
function FirstLeave({ hireDate }: { hireDate: string }) {
  const first = addYears(hireDate, 1);
  const left = daysBetween(today(), first);
  if (left <= 0) return null;
  const passed = Math.max(0, 1 - left / daysBetween(hireDate, first));
  return (
    <>
      <p><strong>İlk izin hakkınız en geç {formatDate(first)}</strong></p>
      <div className="ez-first" aria-hidden="true"><i style={{ width: `${Math.round(passed * 100)}%` }} /></div>
    </>
  );
}
