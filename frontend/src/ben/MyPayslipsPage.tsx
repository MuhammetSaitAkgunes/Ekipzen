import { ApiError } from "../api/client";
import { useMyPayslip, useMyPayslips, type MyPayslip } from "../api/me";
import { AmountsTable, type AmountRow } from "../bordro/AmountsTable";
import { lines } from "../bordro/labels";
import { listEarnings } from "../bordro/rows";
import { formatMonth, useMonth } from "../puantaj/month";
import { Button } from "../ui/Button";
import { formatDay } from "../ui/dates";
import { Loaded } from "../ui/Loaded";
import { Section } from "../ui/Section";
import { formatMoney } from "../ui/money";
import { useMyCompanyId } from "./MyFrame";

/** Çalışanın kendi bordroları; yalnız müşavirin onayladığı aylar. */
export function MyPayslipsPage() {
  const companyId = useMyCompanyId();
  const months = useMyPayslips(companyId);
  const { month, setMonth } = useMonth("");
  return (
    <>
      <h1>Bordrolarım</h1>
      <Loaded query={months}>
        {(list) => {
          // Adreste ay yoksa ya da o ayın onayı düştüyse en yenisi açılır.
          const open = list.find((listed) => listed.month.startsWith(month || "yok")) ?? list[0];
          if (!open) return <p className="ez-hint">Henüz onaylanmış bir bordronuz yok. Mali müşavir ayın bordrosunu onaylayınca burada görünür.</p>;
          return (
            <>
              <OpenPayslip key={open.month} companyId={companyId} month={open.month} />
              {list.length > 1 && (
                <Section title="Öteki aylar">
                  <div className="ez-actions">
                    {list.filter((listed) => listed !== open).map((listed) => {
                      const other = listed.month.slice(0, 7);
                      return <Button key={other} variant="secondary" onClick={() => setMonth(other)}>{formatMonth(other)}</Button>;
                    })}
                  </div>
                </Section>
              )}
            </>
          );
        }}
      </Loaded>
    </>
  );
}

function OpenPayslip({ companyId, month }: { companyId: number; month: string }) {
  const payslip = useMyPayslip(companyId, month);
  // Müşavir onayını bu sırada geri almış olabilir; önceden okunan tutar da gösterilmez.
  if (payslip.error instanceof ApiError && payslip.error.status === 404) return <p className="ez-hint">Bu ayın onayı geri alındı. Yeniden onaylanınca burada görünür.</p>;
  return <Loaded query={payslip}>{(data) => <Payslip payslip={data} />}</Loaded>;
}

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
  <Section title={formatMonth(payslip.month.slice(0, 7))}>
    <p>Elinize geçen</p>
    <p className="ez-figure">{formatMoney(payslip.amountPayable)}</p>
    <p className="ez-hint">{payslip.premiumDays} prim günü. Mali müşavir {formatDay(payslip.approvedAtUtc)} günü onayladı.</p>
    <AmountsTable title="Kazançlar" rows={listEarnings(payslip)} />
    <AmountsTable title="Kesintiler" rows={listDeductions(payslip)} />
    <AmountsTable
      title="Hesapta kullanılan tutarlar"
      rows={[
        { name: lines.PremiumBase, amount: payslip.premiumBase }, { name: lines.TaxBase, amount: payslip.taxBase },
        { name: lines.CumulativeTaxBase, amount: payslip.cumulativeTaxBase }, { name: lines.IncomeTaxExemption, amount: payslip.incomeTaxExemption },
      ]}
    />
    {!payslip.appliesMinimumWageExemption && <p className="ez-hint">Asgari ücretin vergi istisnası bu işyerinde uygulanmadı. İstisna yalnız bir işyerinde kullanılır; başka bir işyerinde çalışmıyorsanız firmanıza sorun.</p>}
    <p className="ez-hint">Bu sayfa bilgi içindir. Resmî bordronuzu firmanızdan isteyebilirsiniz; tutarlar farklıysa firmanıza ya da müşavire sorun.</p>
  </Section>
);
