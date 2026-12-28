import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { reloadPay } from "../api/pay";

/** Listenin yerini alan form: hangi kayıt açık, kapanınca ne yazıyor. Kapanmadan önce kayıtlar tazelenir. */
export function useTermEditor<T>(companyId: number) {
  const queryClient = useQueryClient();
  const [opened, setOpened] = useState<T | "new">();
  const [message, setMessage] = useState<string>();
  return {
    isOpen: opened !== undefined,
    initial: opened === "new" ? undefined : opened,
    message,
    open: (term: T | "new") => setOpened(term),
    close: async (text?: string) => {
      await reloadPay(queryClient, companyId);
      setOpened(undefined);
      setMessage(text);
    },
  };
}
