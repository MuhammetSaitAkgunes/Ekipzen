import { useEffect, useRef } from "react";
import type { ApiError } from "../api/client";

/** Form, basılan düğmenin yerini alır; klavye ve ekran okuyucu sayfanın başına düşmemeli, hatada yanlış kutuya gitmeli. */
export function useFocusedForm(error: ApiError | undefined) {
  const form = useRef<HTMLFormElement>(null);
  useEffect(() => form.current?.querySelector<HTMLElement>("input, select")?.focus(), []);
  useEffect(() => {
    if (error) form.current?.querySelector<HTMLElement>("[aria-invalid]")?.focus();
  }, [error]);
  return form;
}
