import type { ReactNode } from "react";
import { Button } from "./Button";
import { Notice } from "./Notice";

/** Eldeki liste eksik ya da eski: nedeni ve yeniden okuma düğmesi. */
export const RetryNotice = ({ busy, onRetry, children }: { busy: boolean; onRetry: () => void; children: ReactNode }) => (
  <Notice tone="warning" role="status" actions={<Button variant="quiet" icon="retry" disabled={busy} onClick={onRetry}>{busy ? "Deneniyor…" : "Yeniden dene"}</Button>}>
    {children}
  </Notice>
);
