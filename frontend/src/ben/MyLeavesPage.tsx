import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import type { LeaveStatus, LeaveType } from "../api/leaves";
import { reloadMyLeaves, requestLeave, takeBackLeave, useMyLeaves, useMyLeaveTypes, useMyProfile, type MyLeave } from "../api/me";
import { formatDays, statuses, tones } from "../izin/fields";
import { LeaveForm } from "../izin/LeaveForm";
import { formatRange } from "../izin/LeaveRow";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { Empty } from "../ui/Empty";
import { FormError, useSubmit } from "../ui/form";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { Balance } from "./Balance";
import { DateBox } from "./DateBox";
import { useMyCompanyId } from "./MyFrame";
import { MyPage } from "./MyPage";

/** Çalışanın kalan izni, yeni isteği ve isteklerinin durumu. */
export function MyLeavesPage() {
  const companyId = useMyCompanyId();
  const queryClient = useQueryClient();
  const leaves = useMyLeaves(companyId);
  const types = useMyLeaveTypes(companyId);
  const hireDate = useMyProfile(companyId).data!.hireDate;
  // Formla birlikte doğar; bağlantı koptuğunda yinelenen istek aynı numarayı taşır.
  const [requestId, setRequestId] = useState<string>();
  const [sent, setSent] = useState(false);

  if (requestId && types.data) {
    return (
      <MyPage title="İzin iste" isForm>
        <LeaveForm types={types.data} button="Gönder" screen="phone" onLeave={() => setRequestId(undefined)} save={async (leave) => {
          await requestLeave(companyId, requestId, leave);
          await reloadMyLeaves(queryClient, companyId);
          setRequestId(undefined);
          setSent(true);
        }} />
      </MyPage>
    );
  }

  const open = () => {
    setSent(false);
    setRequestId(crypto.randomUUID());
  };
  return (
    <MyPage title="İzinlerim" top={leaves.data && types.data && <Balance leaves={leaves.data} hireDate={hireDate} />}>
      <Loaded query={types}>
        {(known) => (
          <Loaded query={leaves}>
            {({ requests }) => (
              <>
                <Button variant="moon" size="lg" block icon="plus" onClick={open}>İzin iste</Button>
                {sent && <Notice role="status"><p>İsteğiniz firmaya iletildi. Sonucunu burada görürsünüz.</p></Notice>}
                <Requests companyId={companyId} requests={requests} types={known} />
              </>
            )}
          </Loaded>
        )}
      </Loaded>
    </MyPage>
  );
}

function Requests({ companyId, requests, types }: { companyId: number; requests: MyLeave[]; types: LeaveType[] }) {
  if (requests.length === 0) return <Empty title="Henüz izin yok" />;
  return (
    <ul className="ez-reqs" aria-label="İzinleriniz">
      {requests.map((request) => <Request key={request.id} companyId={companyId} request={request} typeName={types.find(({ code }) => code === request.type)?.name ?? "İzin"} />)}
    </ul>
  );
}

const nameOf = (status: LeaveStatus) => (status === "Pending" ? "Bekliyor" : statuses[status]);

function Request({ companyId, request, typeName }: { companyId: number; request: MyLeave; typeName: string }) {
  const { startDate, endDate, status, days, note, message, canTakeBack } = request;
  return (
    <li className="ez-req">
      <DateBox start={startDate} end={endDate} />
      <div>
        <div className="ez-req__top">
          <h2>{typeName}{days !== null && `, ${formatDays(days)}`}</h2>
          <Badge tone={tones[status]} icon={status === "Pending" ? "clock" : undefined}>{nameOf(status)}</Badge>
        </div>
        {note && <p><span className="ez-sr">Notunuz: </span>{note}</p>}
        {message && <p className="ez-quote"><span className="ez-sr">Firmanın açıklaması: </span>{message}</p>}
        {canTakeBack && <TakeBack companyId={companyId} request={request} range={formatRange(startDate, endDate)} />}
      </div>
    </li>
  );
}

function TakeBack({ companyId, request, range }: { companyId: number; request: MyLeave; range: string }) {
  const queryClient = useQueryClient();
  const reload = () => reloadMyLeaves(queryClient, companyId);
  const { busy, error, submit } = useSubmit(async () => {
    await takeBackLeave(companyId, request);
    await reload();
  });
  return (
    <>
      <FormError error={error} />
      {error?.status === 409
        ? <Button variant="secondary" icon="retry" onClick={() => void reload()}>Güncel durumu göster</Button>
        : <Button variant="secondary" icon="undo" aria-label={`Geri al: ${range}`} disabled={busy} onClick={() => void submit()}>{busy ? "Geri alınıyor…" : "Geri al"}</Button>}
    </>
  );
}
