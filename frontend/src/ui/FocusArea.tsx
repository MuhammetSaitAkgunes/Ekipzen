import type { ReactNode, RefObject } from "react";

/** Odağı başka yerden alan bölüm: sayfa oraya kayar, ekran okuyucu oradan okur. Halka içindeki kutunun çevresindedir. */
export const FocusArea = ({ ref, children }: { ref: RefObject<HTMLDivElement | null>; children: ReactNode }) => (
  <div ref={ref} tabIndex={-1} className="ez-area">{children}</div>
);
