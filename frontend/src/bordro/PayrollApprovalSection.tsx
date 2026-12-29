import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiError } from "../api/client";
import { reloadPay } from "../api/pay";
import { approvePayroll, withdrawPayroll, type PayrollMonth } from "../api/payroll";
import type { Month } from "../api/timesheets";
import { useOpenCompany } from "../firma/CompanyFrame";
import { useFocusedForm } from "../izin/useFocusedForm";
import { formatMonth } from "../puantaj/month";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatMoment } from "../ui/dates";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { Section } from "../ui/Section";
import { states } from "./labels";

type Props = { companyId: number; month: Month; payroll: PayrollMonth };

/** Müşavirin onayı ve geri alması. Firma yetkilisi yalnız durumu görür. */
export function PayrollApprovalSection({ companyId, month, payroll }: Props) {
  const queryClient = useQueryClient();
  const { role } = useOpenCompany();
  const [message, setMessage] = useState<string>();
  const inForce = payroll.history.find(({ isInForce }) => isInForce);
  const { name, tone } = states[payroll.state];

  /** Arada bordro değişmiş ya da başkası onaylamış olabilir; hatanın yanında güncel bordro görünmeli. */
  const run = async (action: () => Promise<void>, done: string) => {
    setMessage(undefined);
    try {
      await action();
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) await reloadPay(queryClient, companyId);
      throw error;
    }
    await reloadPay(queryClient, companyId);
    setMessage(done);
  };

  return (
    <Section title="Müşavir onayı" actions={<Badge tone={tone}>{name}</Badge>}>
      {message && <p className="ez-notice" role="status">{message}</p>}
      <p>
        {inForce
          ? `${inForce.approvedBy} ${formatMoment(inForce.approvedAtUtc)} tarihinde onayladı. Hesaplanan personel kendi girişinden yalnız kendi bordrosunu görüyor.`
          : "Onaydan önce hiçbir personel bordrosunu göremez."}
      </p>
      {role !== "Advisor" && <p className="ez-hint">Bordroyu yalnız mali müşavir onaylayabilir ve onayını geri alabilir.</p>}
      {role === "Advisor" && (inForce
        ? <Withdraw key="geri-al" withdraw={(reason) => run(() => withdrawPayroll(companyId, month, inForce.id, reason), "Onay geri alındı.")} />
        : <Approve key="onayla" month={month} payroll={payroll} approve={(requestId, accepts) => run(() => approvePayroll(companyId, month, requestId, payroll.fingerprint!, accepts), `${formatMonth(month)} bordrosu onaylandı.`)} />)}
    </Section>
  );
}

type ApproveProps = { month: Month; payroll: PayrollMonth; approve: (requestId: string, acceptsOpenItems: boolean) => Promise<void> };

function Approve({ month, payroll: { fingerprint, hasOpenItems, people }, approve }: ApproveProps) {
  // Onay görülen bordroya bağlıdır: hesap değişince yeni bir onay istenir, yanıtı gelmeyen istek ise aynı numarayla yinelenir.
  const [asked, setAsked] = useState<{ requestId: string; fingerprint: string; accepts: boolean }>();
  const { busy, error, submit, clearError } = useSubmit(() => approve(asked!.requestId, asked!.accepts));

  if (fingerprint === null) return <><FormError error={error} /><p className="ez-hint">Hesaplanabilen kimse olmadığı için onaylanacak bir bordro yok.</p></>;
  if (asked?.fingerprint !== fingerprint) {
    return (
      <>
        <FormError error={error} />
        <Button onClick={() => { clearError(); setAsked({ requestId: crypto.randomUUID(), fingerprint, accepts: false }); }}>Bordroyu onayla</Button>
      </>
    );
  }
  const calculated = people.filter(({ grossPay }) => grossPay !== null).length;
  return (
    <div className="ez-panel" role="group" aria-label="Bordroyu onayla">
      <p>{`${formatMonth(month)} bordrosu bu haliyle dondurulur. Hesaplanan ${calculated} kişi kendi bordrosunu kendi girişinden görebilir. Onay, gerekirse gerekçeyle geri alınır.`}</p>
      {hasOpenItems && (
        <label className="ez-check">
          <input type="checkbox" checked={asked.accepts} onChange={(event) => setAsked({ ...asked, accepts: event.target.checked })} />
          Hesaplanamayan, karşılaştırılmamış, farklı çıkan ya da önceki ayların eski haline dayanan kişileri gördüm.
        </label>
      )}
      <FormError error={error} />
      <div className="ez-actions">
        <Button disabled={busy || (hasOpenItems && !asked.accepts)} onClick={() => void submit()}>{busy ? "Onaylanıyor…" : "Onaylıyorum"}</Button>
        <Button variant="secondary" onClick={() => { clearError(); setAsked(undefined); }}>Vazgeç</Button>
      </div>
    </div>
  );
}

function Withdraw({ withdraw }: { withdraw: (reason: string) => Promise<void> }) {
  const [asking, setAsking] = useState(false);
  return asking
    ? <WithdrawForm withdraw={withdraw} onLeave={() => setAsking(false)} />
    : <Button variant="secondary" onClick={() => setAsking(true)}>Onayı geri al</Button>;
}

function WithdrawForm({ withdraw, onLeave }: { withdraw: (reason: string) => Promise<void>; onLeave: () => void }) {
  const [reason, setReason] = useState("");
  const { busy, error, submit } = useSubmit(() => withdraw(reason));
  const form = useFocusedForm(error);
  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <p>Onay geri alınınca personel bu ayın bordrosunu göremez. Onayın kaydı ve gerekçeniz silinmez.</p>
      <Field label="Neden geri alınıyor" autoComplete="off" value={reason} error={fieldError(error, "Reason")} onChange={(event) => setReason(event.target.value)} />
      <FormError error={error} shown={["Reason"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Geri alınıyor…" : "Onayı geri al"}</Button>
        <Button variant="secondary" onClick={onLeave}>Vazgeç</Button>
      </div>
    </form>
  );
}
