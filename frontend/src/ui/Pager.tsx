import type { ReactNode } from "react";
import { Button } from "./Button";

type Props = { page: number; pages: number; onPage: (page: number) => void; children: ReactNode };

/** Listenin altındaki sayım ve sayfa düğmeleri. @param children Sayım, ör. "12 personel". */
export const Pager = ({ page, pages, onPage, children }: Props) => (
  <nav className="ez-pager" aria-label="Sayfalar">
    <span role="status">{children}{pages > 1 && `, sayfa ${page} / ${pages}`}</span>
    {pages > 1 && (
      <>
        <Button variant="soft" icon="left" disabled={page <= 1} onClick={() => onPage(page - 1)}>Önceki</Button>
        <Button variant="soft" disabled={page >= pages} onClick={() => onPage(page + 1)}>Sonraki</Button>
      </>
    )}
  </nav>
);
