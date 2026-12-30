import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import {
  adjustBalance, createLeave, reloadLeaves, useEmployeeLeaves, useLeaveTypes, type EmployeeLeaves, type LeaveAccount, type LeaveEntry, type LeaveOwner, type LeaveType,
} from "../api/leaves";
import { Button } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { formatChange, formatDays, movementKinds } from "./fields";
import { LeaveForm } from "./LeaveForm";
import { LeaveRow } from "./LeaveRow";
import { MovementForm } from "./MovementForm";

type Form = { kind: "leave" | "Opening" | "Adjustment"; requestId: string };

const titles = { leave: "İzin gir", Opening: "Açılış bakiyesi gir", Adjustment: "Bakiyeyi düzelt" };

/** Personelin izinleri ve yıllık izin defteri. Talep ile kararı ayrı adımlardır. */
export function LeavesSection(owner: LeaveOwner) {
  const queryClient = useQueryClient();
  const leaves = useEmployeeLeaves(owner);
  const types = useLeaveTypes(owner.companyId);
  const [form, setForm] = useState<Form>();
  const [message, setMessage] = useState<string>();
  const open = (kind: Form["kind"]) => setForm({ kind, requestId: crypto.randomUUID() });

  const close = async (text?: string) => {
    await reloadLeaves(queryClient, owner.companyId);
    setForm(undefined);
    setMessage(text);
  };

  if (form) {
    return (
      <Section title={titles[form.kind]}>
        <OpenForm owner={owner} form={form} types={types.data ?? []} onDone={close} />
      </Section>
    );
  }

  return (
    <Section title="İzinler" actions={leaves.data && types.data && <Button variant="soft" icon="plus" onClick={() => open("leave")}>İzin gir</Button>}>
      {message && <Notice role="status"><p>{message}</p></Notice>}
      <Loaded query={types}>
        {(known) => <Loaded query={leaves}>{(data) => <Content owner={owner} data={data} types={known} onOpen={open} />}</Loaded>}
      </Loaded>
    </Section>
  );
}

type OpenFormProps = { owner: LeaveOwner; form: Form; types: LeaveType[]; onDone: (message?: string) => Promise<void> };

function OpenForm({ owner, form: { kind, requestId }, types, onDone }: OpenFormProps) {
  const leave = () => void onDone();
  if (kind === "leave") {
    return (
      <LeaveForm types={types} onLeave={leave} save={async (details) => {
        await createLeave(owner, requestId, details);
        await onDone("İzin kaydedildi, onay bekliyor.");
      }} />
    );
  }
  return (
    <MovementForm kind={kind} onLeave={leave} save={async (movement) => {
      await adjustBalance(owner, requestId, movement);
      await onDone("Bakiye kaydedildi.");
    }} />
  );
}

type ContentProps = { owner: LeaveOwner; data: EmployeeLeaves; types: LeaveType[]; onOpen: (kind: Form["kind"]) => void };

function Content({ owner, data: { accounts, requests }, types, onOpen }: ContentProps) {
  const [current, ...earlier] = accounts;
  return (
    <>
      {requests.length === 0
        ? <p>Kayıtlı izin yok.</p>
        : <ul className="ez-items ez-items--open" aria-label="İzin talepleri">{requests.map((request) => <LeaveRow key={request.id} owner={owner} request={request} types={types} />)}</ul>}
      {current && <Ledger account={current} title="Yıllık izin bakiyesi" onOpen={onOpen} />}
      {earlier.map((account) => <Ledger key={account.start} account={account} title={`Önceki dönem: ${formatDate(account.start)} - ${formatDate(account.end!)}`} />)}
    </>
  );
}

/** @property onOpen Yalnız süren (ya da en son) dönemde: açılış ve düzeltme düğmeleri. */
type LedgerProps = { account: LeaveAccount; title: string; onOpen?: (kind: "Opening" | "Adjustment") => void };

function Ledger({ account: { available, lacksOpening, entries }, title, onOpen }: LedgerProps) {
  const hasOpening = entries.some(({ kind }) => kind === "Opening");
  return (
    <section aria-label={title} className="ez-part">
      <div className="ez-part__head">
        <h3>{title}: {formatDays(available)}</h3>
        {onOpen && !hasOpening && <Button variant="quiet" onClick={() => onOpen("Opening")}>Açılış bakiyesi gir</Button>}
        {onOpen && <Button variant="quiet" onClick={() => onOpen("Adjustment")}>Bakiyeyi düzelt</Button>}
      </div>
      {lacksOpening && <Notice tone="warning"><p>Açılış bakiyesi girilmedi, gerçek bakiye daha az olabilir.</p></Notice>}
      {entries.length === 0 ? <p>İlk hizmet yılı dolmadı, kazanılmış izin yok.</p> : <Entries entries={entries} />}
    </section>
  );
}

const entryTitle = ({ kind, serviceYear }: LeaveEntry) => (kind === null ? `${serviceYear}. hizmet yılı doldu` : movementKinds[kind]);

const Entries = ({ entries }: { entries: LeaveEntry[] }) => (
  <div className="ez-table-wrap">
    <table className="ez-table">
      <thead>
        <tr>
          <th scope="col">Tarih</th>
          <th scope="col">Hareket</th>
          <th scope="col">Gün</th>
          <th scope="col">Bakiye</th>
        </tr>
      </thead>
      <tbody>
        {entries.map((entry) => (
          <tr key={`${entry.date}-${entry.kind}-${entry.leaveRequestId}-${entry.balance}`}>
            <td>{formatDate(entry.date)}</td>
            <td>{entryTitle(entry)}{entry.note && <span className="ez-meta"> ({entry.note})</span>}</td>
            <td>{formatChange(entry.days)}</td>
            <td>{formatDays(entry.balance)}</td>
          </tr>
        ))}
      </tbody>
    </table>
  </div>
);
