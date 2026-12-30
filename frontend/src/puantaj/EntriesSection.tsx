import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { closeLeave, useLeaveTypes, type LeaveOwner, type LeaveRequest } from "../api/leaves";
import { reloadTimesheets, withdrawEntry, type EmployeeTimesheet, type Month, type EntryKind, type TimesheetEntry } from "../api/timesheets";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { Confirm } from "../ui/Confirm";
import { formatDate } from "../ui/dates";
import { Item } from "../ui/Item";
import { Notice } from "../ui/Notice";
import type { IconName } from "../ui/Icon";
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
    <Section title="İstisnalar" actions={!isClosed && <Button variant="soft" icon="plus" onClick={() => setOpened({ requestId: crypto.randomUUID() })}>İstisna yaz</Button>}>
      {notice && <Notice role="status"><p>{notice}</p></Notice>}
      {person.entries.length + person.leaves.length === 0 && <p>İstisna yok, ay tam sayılıyor.</p>}
      <ul className="ez-items ez-items--inset">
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

const icons: Record<EntryKind, IconName> = { Absence: "missing", Overtime: "clock", ExtraHours: "clock", RestDayWork: "sun", HolidayWork: "star", MealDays: "cash" };

type EntryRowProps = { entry: TimesheetEntry; isClosed: boolean; onEdit: () => void; onWithdraw: () => Promise<void> };

function EntryRow({ entry: { entry, unreadable }, isClosed, onEdit, onWithdraw }: EntryRowProps) {
  const [asking, setAsking] = useState(false);
  const name = `${entryKinds[entry.kind]}, ${amountOf(entry)}`;
  return (
    <Item
      icon={icons[entry.kind]}
      title={entryKinds[entry.kind]}
      badges={unreadable && <Badge tone="danger">Okunamıyor</Badge>}
      details={<><p>{amountOf(entry)}</p>{entry.note && <p className="ez-meta">{entry.note}</p>}</>}
      actions={!isClosed && (
        <>
          {!unreadable && <Button variant="quiet" aria-label={`Düzelt: ${name}`} onClick={onEdit}>Düzelt</Button>}
          <Button variant="quiet" aria-label={`Geri al: ${name}`} onClick={() => setAsking(true)}>Geri al</Button>
        </>
      )}
    >
      {asking && <Confirm label={`Geri al: ${name}`} question="Bu kayıt puantajda sayılmayacak." button="Geri al" action={onWithdraw} onCancel={() => setAsking(false)} />}
    </Item>
  );
}

type LeaveRowProps = { companyId: number; leave: LeaveRequest; isClosed: boolean; onCancel: () => Promise<void> };

/** Buradan yalnız rapor iptal edilir; öteki izinlerin kararı ve bakiyesi izin ekranındadır. */
function LeaveRow({ companyId, leave: { leave, status, unreadable }, isClosed, onCancel }: LeaveRowProps) {
  const [asking, setAsking] = useState(false);
  const typeName = useLeaveTypes(companyId).data?.find(({ code }) => code === leave.type)?.name ?? "İzin";
  const range = formatRange(leave.startDate, leave.endDate);
  const isSick = leave.type === SICK;
  const name = `${typeName}, ${range}`;
  return (
    <Item
      icon={isSick ? "heart" : "sun"}
      title={typeName}
      badges={(
        <>
          {status === "Pending" && <Badge tone="warning" icon="clock">Onay bekliyor</Badge>}
          {unreadable && <Badge tone="danger">Okunamıyor</Badge>}
        </>
      )}
      details={<p>{range}</p>}
      actions={isSick && !isClosed && <Button variant="quiet" aria-label={`İptal et: ${name}`} onClick={() => setAsking(true)}>İptal et</Button>}
    >
      {asking && <Confirm label={`İptal et: ${name}`} question="Rapor iptal edilecek, günler yeniden çalışılmış sayılacak." button="İptal et" action={onCancel} onCancel={() => setAsking(false)} />}
    </Item>
  );
}
