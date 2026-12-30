import type { ReactNode } from "react";
import { ApiError } from "../api/client";
import { useMyPayslip, useMyPayslips, type MyPayslip } from "../api/me";
import { AmountsTable, type AmountRow } from "../bordro/AmountsTable";
import { lines } from "../bordro/labels";
import { listEarnings } from "../bordro/rows";
import { formatMonth, useMonth } from "../puantaj/month";
import { Button } from "../ui/Button";
import { formatDay } from "../ui/dates";
import { Folder } from "../ui/Drawings";
import { Empty } from "../ui/Empty";
import { Icon } from "../ui/Icon";
import { Loaded } from "../ui/Loaded";
import { Notice } from "../ui/Notice";
import { Section } from "../ui/Section";
import { formatMoney } from "../ui/money";
import { useMyCompanyId } from "./MyFrame";
import { MyPage } from "./MyPage";

const TITLE = "Bordrolarım";

/** Çalışanın kendi bordroları; yalnız müşavirin onayladığı aylar. */
export function MyPayslipsPage() {
  const companyId = useMyCompanyId();
  const months = useMyPayslips(companyId);
  const { month, setMonth } = useMonth("");
  const list = months.data ?? [];
  // Adreste ay yoksa ya da o ayın onayı düştüyse en yenisi açılır.
  const open = list.find((listed) => listed.month.startsWith(month || "yok")) ?? list[0];

  if (!open) {
    return (
      <MyPage title={TITLE}>
        <Loaded query={months}>
          {() => <Empty title="Henüz bordro yok" drawing={<Folder />}><p>Mali müşavir ayın bordrosunu onaylayınca burada görünür.</p></Empty>}
        </Loaded>
      </MyPage>
    );
  }
  return (
    <OpenPayslip key={open.month} companyId={companyId} month={open.month}>
      {list.length > 1 && (
        <Section title="Öteki aylar">
          <div className="ez-actions">
            {list.filter((listed) => listed !== open).map((listed) => {
              const other = listed.month.slice(0, 7);
              return <Button key={other} variant="soft" onClick={() => setMonth(other)}>{formatMonth(other)}</Button>;
            })}
          </div>
        </Section>
      )}
    </OpenPayslip>
  );
}

function OpenPayslip({ companyId, month, children }: { companyId: number; month: string; children: ReactNode }) {
  const payslip = useMyPayslip(companyId, month);
  // Müşavir onayını bu sırada geri almış olabilir; önceden okunan tutar da gösterilmez.
  const isWithdrawn = payslip.error instanceof ApiError && payslip.error.status === 404;
  return (
    <MyPage title={TITLE} top={!isWithdrawn && payslip.data && <InHand payslip={payslip.data} />}>
      {isWithdrawn
        ? <Notice tone="warning"><p>Bu ayın onayı geri alındı. Yeniden onaylanınca burada görünür.</p></Notice>
        : <Loaded query={payslip}>{(data) => <Payslip payslip={data} />}</Loaded>}
      {children}
    </MyPage>
  );
}

const InHand = ({ payslip: { month, amountPayable, approvedAtUtc } }: { payslip: MyPayslip }) => (
  <>
    <p>{formatMonth(month.slice(0, 7))}, elinize geçen</p>
    <p className="ez-left ez-left--money"><b>{formatMoney(amountPayable)}</b></p>
    <p className="ez-me__note"><Icon name="check" /><span>Mali müşavir {formatDay(approvedAtUtc)} günü onayladı</span></p>
  </>
);

const listDeductions = (payslip: MyPayslip): AmountRow[] => [
  { name: lines.EmployeePremium, amount: payslip.employeePremium },
  { name: lines.EmployeeUnemployment, amount: payslip.employeeUnemployment },
  { name: lines.IncomeTax, amount: payslip.incomeTax },
  { name: lines.StampTax, amount: payslip.stampTax },
  { name: lines.NetPay, amount: payslip.netPay, isTotal: true },
  ...[{ name: lines.Garnishments, amount: payslip.garnishmentTotal }, { name: lines.OtherDeductions, amount: payslip.otherDeductions }].filter(({ amount }) => amount !== 0),
  { name: lines.AmountPayable, amount: payslip.amountPayable, isTotal: true },
];

const Payslip = ({ payslip }: { payslip: MyPayslip }) => (
  <Section title={formatMonth(payslip.month.slice(0, 7))} actions={<span className="ez-meta">{payslip.premiumDays} prim günü</span>}>
    <AmountsTable title="Kazançlar" rows={listEarnings(payslip)} />
    <AmountsTable title="Kesintiler" rows={listDeductions(payslip)} />
    <details className="ez-fold">
      <summary><Icon name="tune" />Hesapta kullanılan tutarlar<Icon name="right" size={18} /></summary>
      <AmountsTable
        title="Matrahlar ve istisna"
        rows={[
          { name: lines.PremiumBase, amount: payslip.premiumBase }, { name: lines.TaxBase, amount: payslip.taxBase },
          { name: lines.CumulativeTaxBase, amount: payslip.cumulativeTaxBase }, { name: lines.IncomeTaxExemption, amount: payslip.incomeTaxExemption },
        ]}
      />
    </details>
    {!payslip.appliesMinimumWageExemption && <Notice tone="warning"><p>Asgari ücretin vergi istisnası bu işyerinde uygulanmadı. İstisna yalnız bir işyerinde kullanılır; başka bir işyerinde çalışmıyorsanız firmanıza sorun.</p></Notice>}
    <p className="ez-meta">Bu sayfa bilgi içindir. Resmî bordronuzu firmanızdan isteyebilirsiniz; tutarlar farklıysa firmanıza ya da müşavire sorun.</p>
  </Section>
);
