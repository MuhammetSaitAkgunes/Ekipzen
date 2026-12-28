import { useQueryClient } from "@tanstack/react-query";
import { useState, type ReactNode } from "react";
import { closeLeave, useLeaveTypes, type LeaveOwner, type LeaveRequest } from "../api/leaves";
import { reloadTimesheets, withdrawEntry, type EmployeeTimesheet, type Month, type TimesheetEntry } from "../api/timesheets";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { FormError, useSubmit } from "../ui/form";
import { Section } from "../ui/Section";
import { EntryForm } from "./EntryForm";
import { entryKinds, formatHours } from "./labels";

/** Düzeltmede form açılırken okunan kayıt tutulur: arkada tazelenen ay, başkasının değişikliğini ezdirirdi. */
type Opened = { requestId: string; replaced?: TimesheetEntry };

const SICK = "sick";

/** Ayın istisnaları: puantaj kayıtları ve izinler. Kapalı ayda yalnız okunur. */
export function EntriesSection({ owner, month, person }: { owner: LeaveOwner; month: Month; person: EmployeeTimesheet }) {
  const isClosed = person.closing !== null;
  const queryClient = useQueryClient();
  const [opened, setOpened] = useState<Opened>();
  const [notice, setNotice] = useState<string>();

  // Ay, form kapanmadan tazelenir; eski toplamlar bir an bile görünmez.
  const finish = async (message?: string) => {
    await reloadTimesheets(queryClient, owner.companyId);
    setOpened(undefined);
    setNotice(message);
  };

  if (opened) {
    return (
      <Section title={opened.replaced ? "Kaydı düzelt" : "İstisna yaz"}>
        <EntryForm owner={owner} month={month} {...opened} onSaved={() => finish("Kaydedildi.")} onLeave={() => void finish()} />
      </Section>
    );
  }

  return (
    <Section title="İstisnalar" actions={!isClosed && <Button onClick={() => setOpened({ requestId: crypto.randomUUID() })}>İstisna yaz</Button>}>
      {notice && <p className="ez-notice" role="status">{notice}</p>}
      {person.entries.length + person.leaves.length === 0 && <p className="ez-hint">Yazılmış istisna yok; ay, çalışma düzeniyle tam sayılıyor.</p>}
      <ul className="ez-docs">
        {person.entries.map((entry) => (
          <EntryRow key={entry.id} entry={entry} isClosed={isClosed} onEdit={() => setOpened({ requestId: crypto.randomUUID(), replaced: entry })} onWithdraw={async () => {
            await withdrawEntry(owner, entry);
            await finish("Kayıt geri alındı.");
          }} />
        ))}
        {person.leaves.map((leave) => (
          <LeaveRow key={`izin-${leave.id}`} companyId={owner.companyId} leave={leave} isClosed={isClosed} onCancel={async () => {
            await closeLeave(owner, leave, "iptal", "");
            await finish("Rapor iptal edildi.");
          }} />
        ))}
      </ul>
    </Section>
  );
}

const formatRange = (start: string, end: string) => (start === end ? formatDate(start) : `${formatDate(start)} - ${formatDate(end)}`);

const amountOf = ({ kind, startDate, endDate, minutes, mealDays }: TimesheetEntry["entry"]) =>
  kind === "MealDays" ? `${mealDays} gün` : [formatRange(startDate!, endDate!), minutes && `${formatHours(minutes)} saat`].filter(Boolean).join(", ");

type EntryRowProps = { entry: TimesheetEntry; isClosed: boolean; onEdit: () => void; onWithdraw: () => Promise<void> };

function EntryRow({ entry: { entry, unreadable }, isClosed, onEdit, onWithdraw }: EntryRowProps) {
  const name = `${entryKinds[entry.kind]}, ${amountOf(entry)}`;
  return (
    <li className="ez-doc">
      <div className="ez-doc__main">
        <p className="ez-doc__title">{entryKinds[entry.kind]}{unreadable && <Badge tone="danger">Okunamıyor</Badge>}</p>
        <p>{amountOf(entry)}</p>
        {entry.note && <p className="ez-hint">{entry.note}</p>}
      </div>
      {!isClosed && (
        <Undo label="Geri al" name={name} question="Bu kayıt puantajda sayılmayacak." action={onWithdraw}>
          {!unreadable && <button type="button" className="ez-link" aria-label={`Düzelt: ${name}`} onClick={onEdit}>Düzelt</button>}
        </Undo>
      )}
    </li>
  );
}

type LeaveRowProps = { companyId: number; leave: LeaveRequest; isClosed: boolean; onCancel: () => Promise<void> };

/** Buradan yalnız rapor iptal edilir; öteki izinlerin kararı ve bakiyesi izin ekranındadır. */
function LeaveRow({ companyId, leave: { leave, status, unreadable }, isClosed, onCancel }: LeaveRowProps) {
  const typeName = useLeaveTypes(companyId).data?.find(({ code }) => code === leave.type)?.name ?? "İzin";
  const range = formatRange(leave.startDate, leave.endDate);
  return (
    <li className="ez-doc">
      <div className="ez-doc__main">
        <p className="ez-doc__title">
          {typeName}
          {status === "Pending" && <Badge tone="warning">Onay bekliyor</Badge>}
          {unreadable && <Badge tone="danger">Okunamıyor</Badge>}
        </p>
        <p>{range}</p>
      </div>
      {leave.type === SICK && !isClosed && <Undo label="İptal et" name={`${typeName}, ${range}`} question="Rapor iptal edilecek, günler yeniden çalışılmış sayılacak." action={onCancel} />}
    </li>
  );
}

type UndoProps = { label: string; name: string; question: string; action: () => Promise<void>; children?: ReactNode };

/** Geri dönüşü olmayan adım ikinci bir basış ister. */
function Undo({ label, name, question, action, children }: UndoProps) {
  const [asking, setAsking] = useState(false);
  const { busy, error, submit, clearError } = useSubmit(action);

  if (!asking) {
    return (
      <div className="ez-doc__actions">
        {children}
        <button type="button" className="ez-link" aria-label={`${label}: ${name}`} onClick={() => setAsking(true)}>{label}</button>
      </div>
    );
  }
  return (
    <div className="ez-panel" role="group" aria-label={`${label}: ${name}`}>
      <p>{question}</p>
      <FormError error={error} />
      <div className="ez-actions">
        <Button disabled={busy} onClick={() => void submit()}>{busy ? "Kaydediliyor…" : label}</Button>
        <Button variant="secondary" onClick={() => { clearError(); setAsking(false); }}>Vazgeç</Button>
      </div>
    </div>
  );
}
