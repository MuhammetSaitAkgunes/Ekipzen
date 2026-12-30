import type { ReactNode } from "react";

const CENTER = 32;
const RADIUS = 28.5;
const pointAt = (degrees: number) => {
  const angle = (degrees * Math.PI) / 180;
  return `${(CENTER + RADIUS * Math.cos(angle)).toFixed(1)} ${(CENTER + RADIUS * Math.sin(angle)).toFixed(1)}`;
};
const arcAt = (index: number) => `M${pointAt(157 + 80 * index)}A${RADIUS} ${RADIUS} 0 0 1 ${pointAt(223 + 80 * index)}`;

/** Yalnız dar ekranda: soldan sağa üç iş, biten dolu, bekleyen kesik çizgi. @param waiting Sırayla ay kapanışı, bordro onayı, belgeler. */
export const FirmRing = ({ waiting, children }: { waiting: readonly boolean[]; children: ReactNode }) => (
  <span className="ez-ring ez-ring--firm">
    <svg viewBox="0 0 64 64" width="64" height="64" aria-hidden="true">
      {waiting.map((isWaiting, index) => (
        <path key={arcAt(index)} className={isWaiting ? "ez-ring__todo" : "ez-ring__fill"} strokeWidth={isWaiting ? 5 : 4.5} d={arcAt(index)} />
      ))}
    </svg>
    {children}
  </span>
);
