/** Bundan kalabalık firmada dilimler seçilmez, halka tek parça yay olur. */
const MOST_SEGMENTS = 40;
const CENTER = 68;
const RADIUS = 62;

const pointAt = (degrees: number) => {
  const angle = ((degrees - 90) * Math.PI) / 180;
  return `${(CENTER + RADIUS * Math.cos(angle)).toFixed(2)} ${(CENTER + RADIUS * Math.sin(angle)).toFixed(2)}`;
};

const arc = (from: number, to: number) => `M${pointAt(from)}A${RADIUS} ${RADIUS} 0 ${to - from > 180 ? 1 : 0} 1 ${pointAt(to)}`;

/** Her dilim bir kişi: kalın dilim hazır, ince dilimde engel var. */
const segmentsOf = (ready: number, total: number) => {
  const step = 360 / total;
  const gap = Math.min(3.2, step * 0.25);
  return Array.from({ length: total }, (_, index) => ({ isReady: index < ready, path: arc(step * index + gap / 2, step * (index + 1) - gap / 2) }));
};

const crowd = (ready: number, total: number) => {
  const border = (360 * ready) / total;
  return [{ isReady: true, path: arc(0, border) }, { isReady: false, path: arc(border, 359.99) }].slice(ready > 0 ? 0 : 1, ready < total ? 2 : 1);
};

/** Kaç kişinin ayının kapanmaya hazır olduğu. */
export function PeopleRing({ ready, total }: { ready: number; total: number }) {
  const segments = total > MOST_SEGMENTS ? crowd(ready, total) : segmentsOf(ready, total);
  return (
    <div className="ez-ring ez-people24">
      <svg viewBox="0 0 136 136" width="136" height="136" aria-hidden="true">
        {segments.map(({ isReady, path }) => <path key={path} className={isReady ? "ez-seg" : "ez-seg ez-seg--no"} d={path} />)}
      </svg>
      <p className="ez-people24__no"><b>{ready}</b> / {total}<small>kişi hazır</small></p>
    </div>
  );
}
