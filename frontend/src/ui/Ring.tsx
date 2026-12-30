import type { ReactNode } from "react";

/** Oranı gösteren halka. Sayı da yazdığı için çizim ekran okuyucuya söylenmez. @param share 0 ile 1 arası. */
export function Ring({ share, size, width, children }: { share: number; size: number; width: number; children?: ReactNode }) {
  const center = size / 2;
  const radius = (size - width) / 2;
  const length = 2 * Math.PI * radius;
  const circle = { cx: center, cy: center, r: radius, strokeWidth: width };
  return (
    <span className="ez-ring">
      <svg viewBox={`0 0 ${size} ${size}`} width={size} height={size} aria-hidden="true">
        <circle className="ez-ring__track" {...circle} />
        {share > 0 && <circle className="ez-ring__fill" {...circle} strokeDasharray={`${length * share} ${length}`} transform={`rotate(-90 ${center} ${center})`} />}
      </svg>
      {children}
    </span>
  );
}
