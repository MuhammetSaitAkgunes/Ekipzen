import type { ReminderRecord } from "../api/reminderSettings";
import { describeOutcome } from "../panel/labels";
import { formatMoment } from "../ui/dates";
import { Section } from "../ui/Section";
import { nameOf } from "./categories";

/** Neyin ne zaman gittiği: kendiliğinden gidenler ve elle yapılanlar, yeniden eskiye. */
export const ReminderHistory = ({ days, records }: { days: number; records: ReminderRecord[] }) => (
  <Section title="Giden hatırlatmalar" help={<p>Son {days} gün.</p>} flush>
    {records.length === 0
      ? <p className="ez-section__body">Son {days} günde giden hatırlatma yok.</p>
      : (
        <div className="ez-table-wrap">
          <table className="ez-table ez-table--top ez-table--stack">
            <thead>
              <tr>
                <th scope="col">Ne zaman</th>
                <th scope="col">Firma</th>
                <th scope="col">Hatırlatılan</th>
                <th scope="col">Sonuç</th>
              </tr>
            </thead>
            <tbody>
              {records.map((record) => (
                <tr key={`${record.companyId}/${record.isToCompany}/${record.reminder.remindedAtUtc}/${record.reminder.remindedBy}`}>
                  <td>{formatMoment(record.reminder.remindedAtUtc)}</td>
                  <td data-label="Firma">{record.companyName}</td>
                  <td data-label="Hatırlatılan">{describeSubject(record)}</td>
                  <td data-label="Sonuç">{describeOutcome(record.reminder)}{!record.isToCompany && " (size)"}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
  </Section>
);

const describeSubject = ({ categories, reminder: { remindedBy } }: ReminderRecord) =>
  remindedBy ? `Elle, ${remindedBy}` : categories.map(nameOf).join(", ");
