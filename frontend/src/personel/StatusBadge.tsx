import { Badge } from "../ui/Badge";
import { formatDate } from "../ui/dates";

export const StatusBadge = ({ terminationDate }: { terminationDate: string | null }) =>
  terminationDate ? <Badge icon="personOut">Ayrıldı: {formatDate(terminationDate)}</Badge> : <Badge tone="success">Çalışıyor</Badge>;
