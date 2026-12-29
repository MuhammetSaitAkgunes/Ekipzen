import { useQueryClient } from "@tanstack/react-query";
import { useState, type ReactNode } from "react";
import { Navigate, useParams } from "react-router";
import { reloadPay } from "../api/pay";
import { saveEntry, saveExternal, usePayrollPerson, type Payslip, type PayrollPersonDetail, type PayrollState, type PersonMonth } from "../api/payroll";
import { useOpenCompany } from "../firma/CompanyFrame";
import { parseId, paths } from "../paths";
import { addMonths, useMonth } from "../puantaj/month";
import { MonthBar } from "../puantaj/MonthBar";
import { MonthLoaded } from "../puantaj/MonthLoaded";
import { Badge } from "../ui/Badge";
import { Button, ButtonLink } from "../ui/Button";
import { formatDate, today } from "../ui/dates";
import { Section } from "../ui/Section";
import { AmountsTable } from "./AmountsTable";
import { ComparisonTable } from "./ComparisonTable";
import { EntryForm, EntrySummary } from "./EntryForm";
import { ExternalForm } from "./ExternalForm";
import { exemptionNotApplied, garnishmentStates, notices, states, taxBaseSources, warnings } from "./labels";
import { ControlMode } from "./PayrollPage";
import { listDeductions, listEarnings, listEmployerCost } from "./rows";

/** Bir kişinin ayı: hesabı satır satır, girdileri ve müşavirin programıyla karşılaştırması. */
export function PayrollPersonPage() {
  const { id: companyId } = useOpenCompany();
  const employeeId = parseId(useParams().employeeId);
  return employeeId === null ? <Navigate to={paths.payroll(companyId)} replace /> : <Person companyId={companyId} employeeId={employeeId} />;
}

function Person({ companyId, employeeId }: { companyId: number; employeeId: number }) {
  const { month, setMonth } = useMonth(addMonths(today().slice(0, 7), -1));
  const owner = { companyId, employeeId, month };
  const detail = usePayrollPerson(owner);
  return (
    <>
      <div className="ez-head">
        <h1>{detail.data ? `${detail.data.firstName} ${detail.data.lastName}, bordro` : "Bordro"}</h1>
        <div className="ez-head__actions">
          <MonthBar month={month} onChange={setMonth} />
          <ButtonLink variant="secondary" to={paths.payroll(companyId, month)}>Bütün personel</ButtonLink>
        </div>
      </div>
      <ControlMode />
      <MonthLoaded query={detail}>{(data) => <Detail key={month} owner={owner} detail={data} />}</MonthLoaded>
    </>
  );
}

function Detail({ owner, detail }: { owner: PersonMonth; detail: PayrollPersonDetail }) {
  const { state, payslips } = detail;
  return (
    <>
      <p><Badge tone={states[state].tone}>{states[state].name}</Badge></p>
      {payslips.length === 0 && <p className="ez-hint">{state === "MonthOpen" ? "Bordro ay kapanınca hesaplanır. Bu ayın girdileri şimdiden yazılabilir." : "Bu kişi kapanan ayda yok."}</p>}
      {payslips.map((payslip) => <PayslipSections key={payslip.hiredOn} payslip={payslip} isRepeated={payslips.length > 1} />)}
      <EntrySection owner={owner} detail={detail} />
      {payslips.length > 0 && <ExternalSection owner={owner} detail={detail} />}
    </>
  );
}

type SectionProps = { owner: PersonMonth; detail: PayrollPersonDetail };

function EntrySection({ owner, detail: { state, entry, debts } }: SectionProps) {
  const editor = useEditor(owner);
  const title = "Ayın girdileri";
  if (editor.isOpen) {
    return (
      <Section title={title}>
        <EntryForm values={entry.values} debts={debts} save={async (values) => { await saveEntry(owner, entry.version, values); await editor.close("Girdiler kaydedildi."); }} onLeave={() => void editor.close()} />
      </Section>
    );
  }
  return (
    <Written title={title} button="Girdileri düzelt" state={state} editor={editor}>
      <EntrySummary values={entry.values} debts={debts} />
    </Written>
  );
}

function ExternalSection({ owner, detail: { state, external, payslips } }: SectionProps) {
  const editor = useEditor(owner);
  const title = "Müşavirin programındaki bordro";
  if (editor.isOpen) {
    return (
      <Section title={title}>
        <ExternalForm amounts={external.amounts} save={async (amounts) => { await saveExternal(owner, external.version, amounts); await editor.close("Tutarlar kaydedildi."); }} onLeave={() => void editor.close()} />
      </Section>
    );
  }
  return (
    <Written title={title} button="Tutarları yaz" state={state} editor={editor}>
      {external.amounts.length === 0
        ? <p className="ez-hint">Henüz yazılmadı. Bütün firmayı tek dosyayla yazmak için bordro sayfasındaki şablonu kullanın.</p>
        : payslips.map(({ hiredOn, comparison }) => <ComparisonTable key={hiredOn} lines={comparison} />)}
    </Written>
  );
}

/** Yazılanın yerini alan form. Kapanmadan önce bordro yeniden okunur. */
function useEditor({ companyId }: PersonMonth) {
  const queryClient = useQueryClient();
  const [isOpen, setOpen] = useState(false);
  const [message, setMessage] = useState<string>();
  return {
    isOpen,
    message,
    open: () => setOpen(true),
    close: async (text?: string) => {
      await reloadPay(queryClient, companyId);
      setOpen(false);
      setMessage(text);
    },
  };
}

type WrittenProps = { title: string; button: string; state: PayrollState; editor: ReturnType<typeof useEditor>; children: ReactNode };

/** Onaylı ayda form açılmaz. */
function Written({ title, button, state, editor, children }: WrittenProps) {
  const isLocked = state === "Approved";
  return (
    <Section title={title} actions={!isLocked && <Button variant="secondary" onClick={editor.open}>{button}</Button>}>
      {editor.message && <p className="ez-notice" role="status">{editor.message}</p>}
      {isLocked && <p className="ez-hint">Bordro onaylı. Değişiklik için önce müşavir onayını geri almalı.</p>}
      {children}
    </Section>
  );
}

function PayslipSections({ payslip, isRepeated }: { payslip: Payslip; isRepeated: boolean }) {
  const { amounts, refusals, basis, garnishments } = payslip;
  const texts = [
    ...(payslip.appliesMinimumWageExemption === false ? [exemptionNotApplied] : []),
    ...payslip.notices.map((notice) => notices[notice]), ...payslip.warnings.map((warning) => warnings[warning]),
  ];
  return (
    <Section title={isRepeated ? `Hesap, ${formatDate(payslip.hiredOn)} girişli dönem` : "Hesap"}>
      {refusals.length > 0 && (
        <section className="ez-form-error" aria-label="Neden hesaplanamadı">
          <p>Bu kişinin bordrosu hesaplanamadı:</p>
          <ul>{refusals.map((refusal) => <li key={refusal}>{refusal}</li>)}</ul>
        </section>
      )}
      {texts.length > 0 && <div className="ez-form-warning" role="status">{texts.map((text) => <p key={text}>{text}</p>)}</div>}
      {amounts && (
        <>
          <p className="ez-hint">
            {amounts.premiumDays} prim günü. Ücret {basis === "Net" ? "net" : "brüt"} kararlaştırılmış. {payslip.taxBasesFrom && taxBaseSources[payslip.taxBasesFrom]}
          </p>
          <AmountsTable title="Kazançlar" rows={listEarnings(amounts)} />
          <AmountsTable title="Kesintiler" rows={listDeductions(amounts)} />
          {garnishments.length > 0 && <ul>{garnishments.map(({ garnishmentId, state }, index) => <li key={garnishmentId}>{index + 1}. sıradaki icra dosyası: {garnishmentStates[state]}</li>)}</ul>}
          <AmountsTable title="İşverenin payı" rows={listEmployerCost(amounts)} />
        </>
      )}
    </Section>
  );
}
