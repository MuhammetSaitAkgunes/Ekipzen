import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import type { LeaveType } from "../api/leaves";
import { reloadMyLeaves, requestLeave, takeBackLeave, useMyLeaves, useMyLeaveTypes, type MyLeave, type MyLeaves } from "../api/me";
import { formatDays, statuses, tones } from "../izin/fields";
import { LeaveForm } from "../izin/LeaveForm";
import { formatRange } from "../izin/LeaveRow";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { FormError, useSubmit } from "../ui/form";
import { Loaded } from "../ui/Loaded";
import { Section } from "../ui/Section";
import { useMyCompanyId } from "./MyFrame";

/** Çalışanın kalan izni, yeni isteği ve isteklerinin durumu. */
export function MyLeavesPage() {
  const companyId = useMyCompanyId();
  const queryClient = useQueryClient();
  const leaves = useMyLeaves(companyId);
  const types = useMyLeaveTypes(companyId);
  // Formla birlikte doğar; bağlantı koptuğunda yinelenen istek aynı numarayı taşır.
  const [requestId, setRequestId] = useState<string>();
  const [sent, setSent] = useState(false);

  if (requestId && types.data) {
    return (
      <Section title="İzin iste">
        <LeaveForm types={types.data} button="Gönder" onLeave={() => setRequestId(undefined)} save={async (leave) => {
          await requestLeave(companyId, requestId, leave);
          await reloadMyLeaves(queryClient, companyId);
          setRequestId(undefined);
          setSent(true);
        }} />
      </Section>
    );
  }

  const open = () => {
    setSent(false);
    setRequestId(crypto.randomUUID());
  };
  return (
    <>
      <h1>İzinlerim</h1>
      {sent && <p className="ez-notice" role="status">İsteğiniz firmaya iletildi. Sonucunu burada görürsünüz.</p>}
      <Loaded query={types}>
        {(known) => (
          <Loaded query={leaves}>
            {(data) => (
              <>
                <Balance leaves={data} />
                <Button size="lg" block onClick={open}>İzin iste</Button>
                <Requests companyId={companyId} requests={data.requests} types={known} />
              </>
            )}
          </Loaded>
        )}
      </Loaded>
    </>
  );
}

const Balance = ({ leaves: { available, pendingDays, lacksOpening } }: { leaves: MyLeaves }) => (
  <section className="ez-section" aria-label="Kalan yıllık izin">
    <p>Kalan yıllık izniniz</p>
    <p className="ez-figure">{formatDays(available)}</p>
    {pendingDays > 0 && <p className="ez-hint">{formatDays(pendingDays)} onay bekliyor, henüz düşülmedi.</p>}
    {lacksOpening && <p className="ez-hint">Önceki yıllarda kullandığınız izinler girilmemiş; gerçek sayı daha düşük olabilir.</p>}
  </section>
);

function Requests({ companyId, requests, types }: { companyId: number; requests: MyLeave[]; types: LeaveType[] }) {
  if (requests.length === 0) return <p className="ez-hint">Henüz izniniz yok.</p>;
  return (
    <Section title="İzinleriniz">
      <ul className="ez-files">
        {requests.map((request) => <Request key={request.id} companyId={companyId} request={request} typeName={types.find(({ code }) => code === request.type)?.name ?? "İzin"} />)}
      </ul>
    </Section>
  );
}

function Request({ companyId, request, typeName }: { companyId: number; request: MyLeave; typeName: string }) {
  const { startDate, endDate, status, days, note, message, canTakeBack } = request;
  const range = formatRange(startDate, endDate);
  return (
    <li>
      <div className="ez-head">
        <h3>{range}</h3>
        <Badge tone={tones[status]}>{statuses[status]}</Badge>
      </div>
      <p>{typeName}{days !== null && `, ${formatDays(days)}`}</p>
      {note && <p className="ez-hint">Notunuz: {note}</p>}
      {message && <p>Firmanın açıklaması: {message}</p>}
      {canTakeBack && <TakeBack companyId={companyId} request={request} range={range} />}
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
        ? <Button variant="secondary" onClick={() => void reload()}>Güncel durumu göster</Button>
        : <Button variant="secondary" aria-label={`Geri al: ${range}`} disabled={busy} onClick={() => void submit()}>{busy ? "Geri alınıyor…" : "Geri al"}</Button>}
    </>
  );
}
