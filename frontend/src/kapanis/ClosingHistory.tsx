import type { ClosingRecord } from "../api/closings";
import { roleLabels } from "../api/companies";
import { formatMoment } from "../ui/dates";
import { Log, type LogEntry } from "../ui/Log";
import { Section } from "../ui/Section";

/** Her kapanış, geri açıldıysa üstünde geri açılışıyla. */
const entriesOf = ({ id, closedAtUtc, closedBy, people, reopening }: ClosingRecord): LogEntry[] => [
  ...(reopening
    ? [{
        key: `${id}-geri`, icon: "undo" as const, title: `${reopening.by} geri açtı`, quote: reopening.reason,
        detail: `${formatMoment(reopening.atUtc)} · ${roleLabels[reopening.role].toLocaleLowerCase("tr-TR")}`,
      }]
    : []),
  { key: `${id}`, icon: "lock", isInForce: !reopening, title: `${closedBy} kapattı`, detail: `${formatMoment(closedAtUtc)} · ${people} kişi` },
];

export const ClosingHistory = ({ records }: { records: ClosingRecord[] }) =>
  records.length === 0 ? null : <Section title="Geçmiş" flush><Log entries={records.flatMap(entriesOf)} /></Section>;
