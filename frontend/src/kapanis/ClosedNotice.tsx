import type { Month, TimesheetClosing } from "../api/timesheets";
import { paths } from "../paths";
import { formatMonth } from "../puantaj/month";
import { ButtonLink } from "../ui/Button";
import { formatMoment } from "../ui/dates";
import { Notice } from "../ui/Notice";

/** Puantaj ekranlarında ayın kapalı olduğunu söyler. */
export const ClosedNotice = ({ companyId, month, closing: { closedAtUtc, closedBy } }: { companyId: number; month: Month; closing: TimesheetClosing }) => (
  <Notice actions={<ButtonLink variant="quiet" to={paths.closing(companyId, month)}>Kapanışı aç</ButtonLink>}>
    <p><strong>{formatMonth(month)} kapalı</strong>, kayıt yazılamaz.</p>
    <p className="ez-meta">{closedBy}, {formatMoment(closedAtUtc)}</p>
  </Notice>
);
