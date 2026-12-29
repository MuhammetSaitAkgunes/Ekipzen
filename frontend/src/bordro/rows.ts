import type { Earning, PayslipAmounts } from "../api/payroll";
import type { AmountRow } from "./AmountsTable";
import { earnings, lines } from "./labels";

/** Sıfır olan ara kalemler yazılmaz, sonuçlar her zaman yazılır. */
const filled = (rows: AmountRow[]) => rows.filter(({ amount, isTotal }) => isTotal || amount !== 0);

export const listEarnings = ({ earnings: list, grossPay }: { earnings: Earning[]; grossPay: number }): AmountRow[] =>
  [...list.map(({ kind, amount }) => ({ name: earnings[kind], amount })), { name: lines.GrossPay, amount: grossPay, isTotal: true }];

export const listDeductions = (amounts: PayslipAmounts) => filled([
  { name: "Prime tabi olmayan yemek", amount: amounts.premiumExemptMeal },
  { name: lines.PremiumBase, amount: amounts.premiumBase, isTotal: true },
  { name: lines.EmployeePremium, amount: amounts.employeePremium },
  { name: lines.EmployeeUnemployment, amount: amounts.employeeUnemployment },
  { name: "Vergiden istisna yemek", amount: amounts.taxExemptMeal },
  { name: "Engellilik indirimi", amount: amounts.disabilityDeduction },
  { name: lines.TaxBase, amount: amounts.taxBase, isTotal: true },
  { name: lines.CumulativeTaxBase, amount: amounts.cumulativeTaxBase },
  { name: "Hesaplanan gelir vergisi", amount: amounts.calculatedIncomeTax },
  { name: lines.IncomeTaxExemption, amount: amounts.incomeTaxExemption },
  { name: lines.IncomeTax, amount: amounts.incomeTax },
  { name: lines.StampTaxExemption, amount: amounts.stampTaxExemption },
  { name: lines.StampTax, amount: amounts.stampTax },
  { name: lines.NetPay, amount: amounts.netPay, isTotal: true },
  { name: lines.Garnishments, amount: amounts.garnishmentTotal },
  { name: lines.OtherDeductions, amount: amounts.otherDeductions },
  { name: lines.AmountPayable, amount: amounts.amountPayable, isTotal: true },
]);

export const listEmployerCost = (amounts: PayslipAmounts) => filled([
  { name: lines.EmployerPremium, amount: amounts.employerPremium },
  { name: "Düşülen işveren indirimi", amount: amounts.employerPremiumDiscount },
  { name: lines.EmployerUnemployment, amount: amounts.employerUnemployment },
  { name: "İşverene toplam maliyet", amount: amounts.employerCost, isTotal: true },
]);
