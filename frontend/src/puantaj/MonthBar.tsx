import type { Month } from "../api/timesheets";
import { Button } from "../ui/Button";
import { addMonths, formatMonth } from "./month";

/** Açık ay ve komşularına geçiş. */
export const MonthBar = ({ month, onChange }: { month: Month; onChange: (month: Month) => void }) => (
  <nav className="ez-month" aria-label="Ay">
    <Button variant="secondary" aria-label={`Önceki ay: ${formatMonth(addMonths(month, -1))}`} onClick={() => onChange(addMonths(month, -1))}>‹</Button>
    <strong role="status">{formatMonth(month)}</strong>
    <Button variant="secondary" aria-label={`Sonraki ay: ${formatMonth(addMonths(month, 1))}`} onClick={() => onChange(addMonths(month, 1))}>›</Button>
  </nav>
);
