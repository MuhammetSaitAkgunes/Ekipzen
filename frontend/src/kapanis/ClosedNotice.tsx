import { Link } from "react-router";
import type { Month, TimesheetClosing } from "../api/timesheets";
import { paths } from "../paths";
import { formatMonth } from "../puantaj/month";
import { formatMoment } from "../ui/dates";

/** Puantaj ekranlarında ayın kapalı olduğunu söyler. */
export const ClosedNotice = ({ companyId, month, closing: { closedAtUtc, closedBy } }: { companyId: number; month: Month; closing: TimesheetClosing }) => (
  <p className="ez-notice">
    {`${formatMonth(month)} kapatıldı (${closedBy}, ${formatMoment(closedAtUtc)}). Sayılar kapanıştaki haliyle durur, aya kayıt yazılamaz. `}
    <Link to={paths.closing(companyId, month)}>Kapanışı aç</Link>
  </p>
);
