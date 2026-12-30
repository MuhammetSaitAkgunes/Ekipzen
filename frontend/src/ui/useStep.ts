import { useState } from "react";
import { ApiError } from "../api/client";

/**
 * Pencerede onaylanan adımın sayfada kalan sonucu. Arada kayıt değişmiş ya da başkası aynı adımı atmışsa (409) pencere
 * kapanır, neden sayfada yazar. @param reload Her iki halde de sayfanın güncel halini okur.
 */
export function useStep(reload: () => Promise<unknown>) {
  const [message, setMessage] = useState<string>();
  const [conflict, setConflict] = useState<ApiError>();

  const run = async (action: Promise<void>, done: string) => {
    try {
      await action;
      setMessage(done);
    } catch (error) {
      if (!(error instanceof ApiError && error.status === 409)) throw error;
      setConflict(error);
    }
    await reload();
  };
  const clear = () => {
    setMessage(undefined);
    setConflict(undefined);
  };
  return { message, conflict, run, clear };
}
