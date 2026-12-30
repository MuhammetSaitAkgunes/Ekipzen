import { useState, type FormEvent } from "react";
import { ApiError } from "../api/client";
import { Notice } from "./Notice";

/** Kişiye gösterilebilir hata; beklenmeyenin ayrıntısı konsola yazılır. */
export function toApiError(cause: unknown) {
  if (cause instanceof ApiError) return cause;
  console.error(cause);
  return new ApiError(0, "Beklenmeyen bir hata oluştu. Sayfayı yenileyip yeniden deneyin.");
}

/** Formun gönderimi: çift tıklamayı ve hatayı tek yerde tutar. */
export function useSubmit(action: () => Promise<void>) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<ApiError>();

  const submit = async (event?: FormEvent) => {
    event?.preventDefault();
    setBusy(true);
    setError(undefined);
    try {
      await action();
    } catch (cause) {
      setError(toApiError(cause));
    } finally {
      setBusy(false);
    }
  };

  return { busy, error, submit, clearError: () => setError(undefined) };
}

export const fieldError = (error: ApiError | undefined, field: string) => error?.fields[field]?.join(" ");

/** Hiçbir kutunun altında gösterilmeyen hatalar. @param shown Kutusunun altında gösterilen alanlar. */
export function FormError({ error, shown = [] }: { error: ApiError | undefined; shown?: string[] }) {
  if (!error) return null;
  const fields = Object.entries(error.fields);
  const rest = fields.filter(([field]) => !shown.includes(field)).flatMap(([, messages]) => messages);
  const text = fields.length > 0 ? rest.join(" ") : error.message;
  return text ? <Notice tone="danger" role="alert"><p>{text}</p></Notice> : null;
}
