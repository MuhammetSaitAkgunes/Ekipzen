import { useQueryClient } from "@tanstack/react-query";
import { useState, type ReactNode } from "react";
import { approveLeave, closeLeave, reloadLeaves, type LeaveOwner, type LeaveRequest, type LeaveType } from "../api/leaves";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { formatDate } from "../ui/dates";
import { Field } from "../ui/Field";
import { FormError, fieldError, useSubmit } from "../ui/form";
import { formatDays, statuses, tones } from "./fields";
import { Icon } from "../ui/Icon";
import { Item } from "../ui/Item";
import { useFocusedForm } from "./useFocusedForm";

/** @property children Satırın başındaki ad; kişinin kendi sayfasında yoktur. */
type Props = { owner: LeaveOwner; request: LeaveRequest; types: LeaveType[]; children?: ReactNode };
type Closing = "ret" | "iptal";

const closingTexts = { ret: { ask: "Talep reddedilsin mi?", button: "Reddet" }, iptal: { ask: "İzin iptal edilsin mi? Düşülen gün bakiyeye döner.", button: "İptal et" } };

export const formatRange = (start: string, end: string) => (start === end ? formatDate(start) : `${formatDate(start)} - ${formatDate(end)}`);

/** Bir izin ve onunla yapılabilecekler: bekleyen onaylanır ya da reddedilir, onaylı olan iptal edilir. */
export function LeaveRow({ owner, request, types, children }: Props) {
  const [closing, setClosing] = useState<Closing>();
  const { leave, status, unreadable } = request;
  const range = formatRange(leave.startDate, leave.endDate);
  return (
    <Item
      icon="sun"
      title={<>{children}{range}</>}
      badges={(
        <>
          <Badge tone={tones[status]} icon={status === "Pending" ? "clock" : undefined}>{statuses[status]}</Badge>
          {request.requestedByEmployee && <Badge icon="phone">Çalışan istedi</Badge>}
        </>
      )}
      details={<Details request={request} types={types} />}
    >
      {!closing && !unreadable && <Actions owner={owner} request={request} label={range} onClose={setClosing} />}
      {closing && <CloseForm owner={owner} request={request} closing={closing} onLeave={() => setClosing(undefined)} />}
    </Item>
  );
}

function Details({ request, types }: { request: LeaveRequest; types: LeaveType[] }) {
  const { leave, status, days, reason, messageToEmployee, unreadable } = request;
  const texts = [["Not", leave.note], ["Gerekçe", reason], ["Çalışana yazılan", messageToEmployee]] as const;
  const name = unreadable ? "Türü okunamıyor" : (types.find(({ code }) => code === leave.type)?.name ?? "İzin");
  return (
    <>
      <p>{name}{days !== null && `, ${formatDays(days)}`}</p>
      {status === "Pending" && days === null && !unreadable && <Warning>Gün sayılamıyor: bu tarihler için çalışma düzeni yok.</Warning>}
      <OverLimit request={request} />
      {texts.map(([label, text]) => text && <p key={label} className="ez-meta">{label}: {text}</p>)}
    </>
  );
}

const Warning = ({ children }: { children: ReactNode }) => <p className="ez-what ez-what--warning"><span><Icon name="warning" size={18} />{children}</span></p>;

const lengthOf = ({ startDate, endDate }: LeaveRequest["leave"]) => (Date.parse(endDate) - Date.parse(startDate)) / 86_400_000 + 1;

/** Kanundaki süre yalnız hatırlatılır: sözleşme fazlasını verebilir, çoğul gebelikte süre uzar. */
function OverLimit({ request: { leave, legalLimit, status } }: { request: LeaveRequest }) {
  const isOpen = status === "Pending" || status === "Approved";
  if (!isOpen || legalLimit === null || lengthOf(leave) <= legalLimit) return null;
  return <Warning>Kanundaki süre {formatDays(legalLimit)}, bu izin {formatDays(lengthOf(leave))}. Fazlası sözleşmeden geliyorsa sorun yok.</Warning>;
}

type ActionsProps = { owner: LeaveOwner; request: LeaveRequest; label: string; onClose: (closing: Closing) => void };

function Actions({ owner, request, label, onClose }: ActionsProps) {
  const queryClient = useQueryClient();
  const [short, setShort] = useState(false);
  const approval = useSubmit(async () => {
    try {
      await approveLeave(owner, request, short);
    } catch (error) {
      if (error instanceof Error && "code" in error && error.code === "leave_balance_short") setShort(true);
      throw error;
    }
    await reloadLeaves(queryClient, owner.companyId);
  });

  if (request.status === "Approved") {
    return (
      <div className="ez-actions">
        <Button variant="quiet" aria-label={`İptal et: ${label}`} onClick={() => onClose("iptal")}>İptal et</Button>
      </div>
    );
  }
  if (request.status !== "Pending") return null;
  return (
    <>
      <div className="ez-actions">
        <Button icon="check" aria-label={`${short ? "Avans izin olarak onayla" : "Onayla"}: ${label}`} disabled={approval.busy} onClick={() => void approval.submit()}>
          {short ? "Avans izin olarak onayla" : "Onayla"}
        </Button>
        <Button variant="secondary" aria-label={`Reddet: ${label}`} onClick={() => onClose("ret")}>Reddet</Button>
        <Button variant="quiet" aria-label={`Talebi geri al: ${label}`} onClick={() => onClose("iptal")}>Talebi geri al</Button>
      </div>
      <FormError error={approval.error} />
      {approval.error?.code === "record_changed" && <Button variant="secondary" onClick={() => void reloadLeaves(queryClient, owner.companyId)}>Güncel durumu göster</Button>}
    </>
  );
}

type CloseProps = { owner: LeaveOwner; request: LeaveRequest; closing: Closing; onLeave: () => void };

function CloseForm({ owner, request, closing, onLeave }: CloseProps) {
  const queryClient = useQueryClient();
  const [reason, setReason] = useState("");
  const [message, setMessage] = useState("");
  const { busy, error, submit } = useSubmit(async () => {
    await closeLeave(owner, request, closing, reason.trim(), message.trim());
    await reloadLeaves(queryClient, owner.companyId);
    onLeave();
  });
  const form = useFocusedForm(error);
  const leave = () => {
    if (error?.status === 409) void reloadLeaves(queryClient, owner.companyId);
    onLeave();
  };
  const isWithdrawal = closing === "iptal" && request.status === "Pending";
  return (
    <form ref={form} className="ez-panel" onSubmit={submit}>
      <p>{isWithdrawal ? "Talep geri alınsın mı?" : closingTexts[closing].ask}</p>
      <Field label="Çalışana açıklama" maxLength={500} autoComplete="off" optional hint="Kendi girişi varsa kişi bunu okur." value={message} error={fieldError(error, "MessageToEmployee")} onChange={(event) => setMessage(event.target.value)} />
      <Field label="Gerekçe" maxLength={500} autoComplete="off" optional hint="İzin kaydında kalır, çalışan görmez." value={reason} error={fieldError(error, "Reason")} onChange={(event) => setReason(event.target.value)} />
      <FormError error={error} shown={["Reason", "MessageToEmployee"]} />
      <div className="ez-actions">
        <Button type="submit" disabled={busy}>{isWithdrawal ? "Talebi geri al" : closingTexts[closing].button}</Button>
        <Button variant="quiet" onClick={leave}>{error?.status === 409 ? "Güncel durumu göster" : "Vazgeç"}</Button>
      </div>
    </form>
  );
}
