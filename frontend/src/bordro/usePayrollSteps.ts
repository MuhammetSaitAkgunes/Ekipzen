import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { reloadPay } from "../api/pay";
import { approvePayroll, withdrawPayroll, type PayrollMonth } from "../api/payroll";
import type { Month } from "../api/timesheets";
import { formatMonth } from "../puantaj/month";
import { useStep } from "../ui/useStep";

/** Açık pencere. Onay görülen bordroya bağlıdır: hesap değişince pencere kapanır ve yeni bir onay istenir. */
type Asked = { step: "approve"; requestId: string; fingerprint: string } | { step: "withdraw"; payrollId: number };

/** Müşavirin iki adımı: bordroyu onaylamak ve onayını gerekçeyle geri almak. */
export function usePayrollSteps(companyId: number, month: Month, { fingerprint, history }: Pick<PayrollMonth, "fingerprint" | "history">) {
  const queryClient = useQueryClient();
  const [asked, setAsked] = useState<Asked>();
  const { message, conflict, run, clear } = useStep(() => reloadPay(queryClient, companyId));
  const inForce = history.find(({ isInForce }) => isInForce);

  const ask = (step: Asked) => {
    clear();
    setAsked(step);
  };

  return {
    message,
    conflict,
    askToApprove: fingerprint === null ? undefined : () => ask({ step: "approve", requestId: crypto.randomUUID(), fingerprint }),
    askToWithdraw: inForce && (() => ask({ step: "withdraw", payrollId: inForce.id })),
    leave: () => setAsked(undefined),
    /** Pencere açıkken çağrılır; yanıtı gelmeyen istek aynı numarayla yinelenir. */
    approve: asked?.step === "approve" && asked.fingerprint === fingerprint
      ? (acceptsOpenItems: boolean) => run(approvePayroll(companyId, month, asked.requestId, asked.fingerprint, acceptsOpenItems), `${formatMonth(month)} bordrosu onaylandı.`)
      : undefined,
    withdraw: asked?.step === "withdraw" ? (reason: string) => run(withdrawPayroll(companyId, month, asked.payrollId, reason), "Onay geri alındı.") : undefined,
  };
}

export type PayrollSteps = ReturnType<typeof usePayrollSteps>;
