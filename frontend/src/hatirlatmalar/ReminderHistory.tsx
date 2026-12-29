import type { ReminderRecord } from "../api/reminderSettings";
import { describeOutcome } from "../panel/labels";
import { formatMoment } from "../ui/dates";
import { nameOf } from "./categories";

/** Neyin ne zaman gittiği: kendiliğinden gidenler ve elle yapılanlar, yeniden eskiye. */
export const ReminderHistory = ({ days, records }: { days: number; records: ReminderRecord[] }) => (
  <section className="ez-section" aria-labelledby="gecmis">
    <div className="ez-head"><h2 id="gecmis">Giden hatırlatmalar</h2></div>
    {records.length === 0
      ? <p className="ez-hint">Son {days} günde giden hatırlatma yok.</p>
      : (
        <>
          <p className="ez-hint">Son {days} gün.</p>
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
        </>
      )}
  </section>
);

const describeSubject = ({ categories, reminder: { remindedBy } }: ReminderRecord) =>
  remindedBy ? `Elle, ${remindedBy}` : categories.map(nameOf).join(", ");
