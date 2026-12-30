import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { closeMonth, reloadClosings, reopenMonth, type MonthClosing } from "../api/closings";
import type { Month } from "../api/timesheets";
import { formatMonth } from "../puantaj/month";
import { useStep } from "../ui/useStep";

/** Açık pencere. Onay listeye bağlıdır: sayılar değişince pencere kapanır ve yeni bir onay istenir. */
type Asked = { step: "close"; requestId: string; fingerprint: string } | { step: "reopen"; closingId: number };

/** Ayı değiştiren iki adım: onaylayıp kapatma ve gerekçeyle geri açma. */
export function useClosingSteps(companyId: number, month: Month, { state, fingerprint, history: [last] }: MonthClosing) {
  const queryClient = useQueryClient();
  const [asked, setAsked] = useState<Asked>();
  const { message, conflict, run, clear } = useStep(() => reloadClosings(queryClient, companyId));

  const ask = (step: Asked) => {
    clear();
    setAsked(step);
  };

  return {
    message,
    conflict,
    askToClose: fingerprint === null ? undefined : () => ask({ step: "close", requestId: crypto.randomUUID(), fingerprint }),
    askToReopen: state === "Closed" && last ? () => ask({ step: "reopen", closingId: last.id }) : undefined,
    leave: () => setAsked(undefined),
    /** Pencere açıkken çağrılır; yanıtı gelmeyen istek aynı numarayla yinelenir. */
    close: asked?.step === "close" && asked.fingerprint === fingerprint
      ? () => run(closeMonth(companyId, month, asked.requestId, asked.fingerprint), `${formatMonth(month)} kapatıldı.`)
      : undefined,
    reopen: asked?.step === "reopen"
      ? (reason: string) => run(reopenMonth(companyId, month, asked.closingId, reason), `${formatMonth(month)} geri açıldı.`)
      : undefined,
  };
}

export type ClosingSteps = ReturnType<typeof useClosingSteps>;
