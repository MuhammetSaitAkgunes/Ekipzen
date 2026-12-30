import { formatRange } from "../izin/LeaveRow";
import { formatShortDate, today } from "../ui/dates";

const dayOf = (iso: string) => String(Number(iso.slice(8)));
const monthOf = (iso: string) => formatShortDate(iso).split(" ")[1];

/** `2026`, yıl değişiyorsa `2026-27`. */
const yearsOf = (start: string, end: string) => [...new Set([start.slice(0, 4), end.slice(0, 4)])].map((year, index) => (index === 0 ? year : year.slice(2))).join("-");

/** Takvim yaprağı gibi tarih. İki aya yayılan izinde başlıkta yıl, altında iki gün yazar. */
export function DateBox({ start, end }: { start: string; end: string }) {
  const isOneMonth = start.slice(0, 7) === end.slice(0, 7);
  return (
    <div className={end < today() ? "ez-date ez-date--past" : "ez-date"}>
      <p className="ez-sr">{formatRange(start, end)}</p>
      <small aria-hidden="true">{isOneMonth ? `${monthOf(start)} ${start.slice(0, 4)}` : yearsOf(start, end)}</small>
      {isOneMonth
        ? <b aria-hidden="true">{start === end ? dayOf(start) : `${dayOf(start)}-${dayOf(end)}`}</b>
        : <><span aria-hidden="true">{formatShortDate(start)}</span><span aria-hidden="true">- {formatShortDate(end)}</span></>}
    </div>
  );
}
