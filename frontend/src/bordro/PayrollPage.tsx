import { useRef } from "react";
import { usePayrollMonth, type PayrollApproval, type PayrollMonth } from "../api/payroll";
import type { Month } from "../api/timesheets";
import { useOpenCompany } from "../firma/CompanyFrame";
import { paths } from "../paths";
import { addMonths, formatMonth, useMonth } from "../puantaj/month";
import { MonthLoaded } from "../puantaj/MonthLoaded";
import { Button, ButtonLink } from "../ui/Button";
import { formatMoment, today } from "../ui/dates";
import { Empty } from "../ui/Empty";
import { FocusArea } from "../ui/FocusArea";
import { FormError } from "../ui/form";
import { Chip } from "../ui/Hero";
import { Log, type LogEntry } from "../ui/Log";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { ExternalFileSection } from "./ExternalFileSection";
import { stateIcons, states } from "./labels";
import { ApproveDialog, WithdrawDialog } from "./PayrollDialogs";
import { PayrollHero } from "./PayrollHero";
import { PayrollSettingsSection } from "./PayrollSettingsSection";
import { PeopleTable, Progress, RefusalNotice } from "./PeopleTable";
import { usePayrollSteps, type PayrollSteps } from "./usePayrollSteps";

/** Kapanmış ayın bordrosu. İlk açılışta biten son ay görünür. */
export function PayrollPage() {
  const { id: companyId } = useOpenCompany();
  const { month } = useMonth(addMonths(today().slice(0, 7), -1));
  return <OpenMonth key={month} companyId={companyId} month={month} />;
}

const notRead = { fingerprint: null, history: [] };

function OpenMonth({ companyId, month }: { companyId: number; month: Month }) {
  const payroll = usePayrollMonth(companyId, month);
  const steps = usePayrollSteps(companyId, month, payroll.data ?? notRead);
  const settings = useRef<HTMLDivElement>(null);
  return (
    <>
      <PayrollHero
        companyId={companyId}
        month={month}
        chips={payroll.data && <Chip icon={stateIcons[payroll.data.state]}>{states[payroll.data.state].name}</Chip>}
        aside={payroll.data && payroll.data.people.length > 0 && <Progress people={payroll.data.people} />}
        actions={payroll.data && <Actions companyId={companyId} month={month} payroll={payroll.data} steps={steps} />}
      />
      {steps.message && <Notice role="status"><p>{steps.message}</p></Notice>}
      <FormError error={steps.conflict} />
      <MonthLoaded query={payroll}>{(data) => <Payroll companyId={companyId} month={month} payroll={data} onOpenSettings={() => settings.current?.focus()} />}</MonthLoaded>
      <FocusArea ref={settings}><PayrollSettingsSection companyId={companyId} month={month} /></FocusArea>
      {payroll.data && steps.approve && <ApproveDialog month={month} payroll={payroll.data} approve={steps.approve} onLeave={steps.leave} />}
      {steps.withdraw && <WithdrawDialog month={month} withdraw={steps.withdraw} onLeave={steps.leave} />}
    </>
  );
}

type Props = { companyId: number; month: Month; payroll: PayrollMonth };

/** Kapanış ekranı seçili ayda açılır. Onaylayan ve onayını geri alan yalnız müşavirdir. */
function Actions({ companyId, month, payroll: { state }, steps }: Props & { steps: PayrollSteps }) {
  const isOpen = state === "MonthOpen";
  return (
    <>
      {!isOpen && <Approval state={state} steps={steps} />}
      <ButtonLink variant={isOpen ? "moon" : "night"} size={isOpen ? "lg" : undefined} icon="moon" to={paths.closing(companyId, month)}>Ay kapanışını aç</ButtonLink>
    </>
  );
}

function Approval({ state, steps: { askToApprove, askToWithdraw } }: { state: PayrollMonth["state"]; steps: PayrollSteps }) {
  const isAdvisor = useOpenCompany().role === "Advisor";
  if (!isAdvisor) return <p>Bordroyu yalnız mali müşavir onaylayabilir.</p>;
  if (state === "Approved") return <Button variant="night" icon="undo" onClick={askToWithdraw}>Onayı geri al</Button>;
  return (
    <>
      <Button variant="moon" size="lg" icon="check" disabled={!askToApprove} onClick={askToApprove}>Bordroyu onayla</Button>
      {!askToApprove && <p>Hesaplanabilen kimse yok.</p>}
    </>
  );
}

const outdated = "Bazı kişilerin vergi matrahı ya da icra toplamı önceki ayların bugünkü haline uymuyor; kim oldukları listede yazıyor.";
/** Düzeltme en eski aydan başlar: her ay bir öncekine dayanır. */
const outdatedBases = {
  MonthOpen: null,
  Draft: `${outdated} Önceki aylardan aynı uyarıyı verenlerin onayını en eskisinden başlayarak geri alıp yeniden onaylayın; bu ay kendiliğinden yeniden hesaplanır.`,
  Approved: `${outdated} Önceki aylardan onayı düşeni ve aynı uyarıyı vereni en eskisinden başlayarak yeniden onaylayın, sonra bu ayın onayını geri alıp yeniden onaylayın.`,
};

function Payroll({ companyId, month, payroll, onOpenSettings }: Props & { onOpenSettings: () => void }) {
  if (payroll.state === "MonthOpen") {
    return (
      <>
        <div role="status">
          <Empty title={`${formatMonth(month)} kapalı değil`}><p>Bordro yalnız kapanan aydan hesaplanır.</p></Empty>
        </div>
        <History records={payroll.history} />
      </>
    );
  }
  return (
    <>
      {payroll.unsupportedMonth && <Notice tone="danger" role="alert"><p>{payroll.unsupportedMonth}</p></Notice>}
      {payroll.hasLostBasis && <Notice tone="warning" role="status"><p>{outdatedBases[payroll.state]}</p></Notice>}
      <RefusalNotice payroll={payroll} onOpenSettings={onOpenSettings} />
      <PeopleTable companyId={companyId} month={month} people={payroll.people} />
      {payroll.state === "Draft" && !payroll.unsupportedMonth && <ExternalFileSection companyId={companyId} month={month} />}
      <History records={payroll.history} />
    </>
  );
}

/** Her onay, geri alındıysa üstünde geri alınışıyla. */
const entriesOf = ({ id, approvedAtUtc, approvedBy, isInForce, withdrawal }: PayrollApproval): LogEntry[] => [
  ...(withdrawal ? [{ key: `${id}-geri`, icon: "undo" as const, title: `${withdrawal.by} onayını geri aldı`, detail: formatMoment(withdrawal.atUtc), quote: withdrawal.reason }] : []),
  {
    key: `${id}`, icon: "check", isInForce, title: `${approvedBy} onayladı`,
    detail: `${formatMoment(approvedAtUtc)}${withdrawal || isInForce ? "" : " · ay geri açıldığı için geçersiz"}`,
  },
];

const History = ({ records }: { records: PayrollMonth["history"] }) =>
  records.length === 0 ? null : <Section title="Onay geçmişi" flush><Log entries={records.flatMap(entriesOf)} /></Section>;
