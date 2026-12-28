import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiError } from "../api/client";
import { closeMonth, reloadClosings, reopenMonth, type MonthClosing, type MonthState } from "../api/closings";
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

type Props = { companyId: number; month: Month; closing: MonthClosing };

const openTexts: Record<Exclude<MonthState, "Closed">, string> = {
  NotFinished: "Ay bitince kapatılabilir. Liste şimdiden düzeltilebilir.",
  Open: "Bu ay henüz kapatılmadı.",
  Reopened: "Ay geri açıldı ve firmanın onayı düştü. Yeniden onaylanıp kapatılmalı.",
};

/** Ayın durumu ve onu değiştiren iki adım: onaylayıp kapatma ve gerekçeyle geri açma. */
export function ApprovalSection({ companyId, month, closing }: Props) {
  const queryClient = useQueryClient();
  const [message, setMessage] = useState<string>();
  const { state, history: [last] } = closing;

  /** Arada ay değişmiş ya da başkası kapatmış olabilir; hatanın yanında güncel liste görünmeli. */
  const run = async (action: () => Promise<void>, done: string) => {
    setMessage(undefined);
    try {
      await action();
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) await reloadClosings(queryClient, companyId);
      throw error;
    }
    await reloadClosings(queryClient, companyId);
    setMessage(done);
  };

  return (
    <Section title="Onay" actions={<Badge tone={states[state].tone}>{states[state].name}</Badge>}>
      {message && <p className="ez-notice" role="status">{message}</p>}
      <p>{state === "Closed" ? `${last!.closedBy} ${formatMoment(last!.closedAtUtc)} tarihinde onaylayıp kapattı. ${closing.people} personelin ayı donduruldu.` : openTexts[state]}</p>
      {state === "Closed"
        ? <Reopen key="ac" month={month} reopen={(reason) => run(() => reopenMonth(companyId, month, last!.id, reason), `${formatMonth(month)} geri açıldı.`)} />
        : <Close key="kapat" month={month} closing={closing} close={(requestId) => run(() => closeMonth(companyId, month, requestId, closing.fingerprint!), `${formatMonth(month)} kapatıldı.`)} />}
    </Section>
  );
}

function Close({ month, closing: { people, fingerprint, state }, close }: { month: Month; closing: MonthClosing; close: (requestId: string) => Promise<void> }) {
  const { role } = useOpenCompany();
  // Onay listeye bağlıdır: sayılar değişince yeni bir onay istenir, yanıtı gelmeyen istek ise aynı numarayla yinelenir.
  const [asked, setAsked] = useState<{ requestId: string; fingerprint: string }>();
  const { busy, error, submit, clearError } = useSubmit(() => close(asked!.requestId));

  if (role !== "CompanyAdmin") return <p className="ez-hint">Ayı firmanın yetkilisi onaylayıp kapatır.</p>;
  if (fingerprint === null) return state === "NotFinished" ? null : <><FormError error={error} /><p className="ez-hint">Önce düzeltilecekler listesi boşalınca kapatılabilir.</p></>;
  if (asked?.fingerprint !== fingerprint) {
    return (
      <>
        <FormError error={error} />
        <Button onClick={() => { clearError(); setAsked({ requestId: crypto.randomUUID(), fingerprint }); }}>Ayı onayla ve kapat</Button>
      </>
    );
  }
  return (
    <div className="ez-panel" role="group" aria-label="Ayı kapat">
      <p>{`${formatMonth(month)}, ${people} personelin sayılarıyla kapatılacak. Sonra bu aya puantaj, izin, ücret ve kural yazılamaz; gerekirse gerekçeyle geri açılır.`}</p>
      <FormError error={error} />
      <div className="ez-actions">
        <Button disabled={busy} onClick={() => void submit()}>{busy ? "Kapatılıyor…" : "Onaylıyorum, kapat"}</Button>
        <Button variant="secondary" onClick={() => { clearError(); setAsked(undefined); }}>Vazgeç</Button>
      </div>
    </div>
  );
}

function Reopen({ month, reopen }: { month: Month; reopen: (reason: string) => Promise<void> }) {
  const [asking, setAsking] = useState(false);
  return asking
    ? <ReopenForm month={month} reopen={reopen} onLeave={() => setAsking(false)} />
    : <Button variant="secondary" onClick={() => setAsking(true)}>Ayı geri aç</Button>;
}

function ReopenForm({ month, reopen, onLeave }: { month: Month; reopen: (reason: string) => Promise<void>; onLeave: () => void }) {
  const [reason, setReason] = useState("");
  const { busy, error, submit } = useSubmit(() => reopen(reason));
  const form = useFocusedForm(error);
  return (
    <form ref={form} className="ez-form" onSubmit={submit}>
      <p>{`${formatMonth(month)} geri açılınca firmanın onayı düşer ve ayın yeniden onaylanması gerekir. Kapanışın kaydı ve gerekçeniz silinmez.`}</p>
      <Field label="Neden geri açılıyor" autoComplete="off" value={reason} error={fieldError(error, "Reason")} onChange={(event) => setReason(event.target.value)} />
      <FormError error={error} shown={["Reason"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{busy ? "Açılıyor…" : "Geri aç"}</Button>
        <Button variant="secondary" onClick={onLeave}>Vazgeç</Button>
      </div>
    </form>
  );
}
