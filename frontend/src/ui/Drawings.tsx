/** Elde çizilmiş süsler. Renkleri temadan gelir, ekran okuyucu atlar. */

/** Tepeler ve gün ışığı. */
export const Hills = () => (
  <svg viewBox="0 0 390 190" preserveAspectRatio="xMidYMax slice" aria-hidden="true">
    <circle className="d-far" cx="306" cy="106" r="92" />
    <circle className="d-sun" cx="306" cy="106" r="46" />
    <path className="d-mid" d="M0 138C54 96 104 96 158 124s96 26 146-6 66-20 86-10v82H0z" />
    <path className="d-far" d="M0 164c60-34 118-24 176-6s136 14 214-24v56H0z" />
    <path className="d-line" d="M46 128v-26M72 120v-18" />
    <circle className="d-far" cx="46" cy="96" r="13" />
    <circle className="d-far" cx="72" cy="98" r="9" />
    <path className="d-near" d="M0 178c90-18 170-14 230-4s110 4 160-8v24H0z" />
  </svg>
);

/** Dosya klasörü. */
export const Folder = () => (
  <svg viewBox="0 0 120 92" width="120" height="92" aria-hidden="true">
    <path className="d-fold" d="M12 24a8 8 0 018-8h22l9 9h49a8 8 0 018 8v45a8 8 0 01-8 8H20a8 8 0 01-8-8z" />
    <path className="d-paper" d="M30 6h42l14 14v52H30z" />
    <path className="d-ink" d="M41 28h28M41 39h34" />
    <path className="d-fold2" d="M6 48a7 7 0 017-8h94a7 7 0 017 8l-5 31a8 8 0 01-8 7H19a8 8 0 01-8-7z" />
    <circle className="d-acc" cx="60" cy="63" r="13" />
    <path className="d-tick" d="M60 69V57M54.5 62.5L60 57l5.5 5.5" />
  </svg>
);

/** Fotoğraf makinesi. */
export const Camera = () => (
  <svg viewBox="0 0 96 70" width="96" height="70" aria-hidden="true">
    <path className="d-fold" d="M8 20a8 8 0 018-8h14l6-8h24l6 8h14a8 8 0 018 8v38a8 8 0 01-8 8H16a8 8 0 01-8-8z" />
    <circle className="d-fold2" cx="48" cy="38" r="18" />
    <circle className="d-acc" cx="48" cy="38" r="10" />
    <circle className="d-moon" cx="77" cy="23" r="3.5" />
  </svg>
);

/** Yer, genişlik ve çatı: sivri ya da düz. */
const houses = [
  { x: 14, y: 92, width: 56, isPitched: true }, { x: 74, y: 58, width: 44, isPitched: false }, { x: 122, y: 104, width: 62, isPitched: true },
  { x: 188, y: 40, width: 50, isPitched: false }, { x: 242, y: 84, width: 58, isPitched: true }, { x: 304, y: 78, width: 46, isPitched: false },
  { x: 354, y: 98, width: 56, isPitched: true },
];

/** Işıkları yanan pencereler; birkaçı karanlık kalır. */
const windowsOf = ({ x, y, width }: (typeof houses)[number]) => {
  const columns = width < 56 ? 2 : 3;
  const step = width / (columns * 2 + 1);
  const rows = Math.floor((188 - y) / 24);
  return Array.from({ length: rows * columns }, (_, index) => ({ row: Math.floor(index / columns), column: index % columns }))
    .filter(({ row, column }) => (row * 3 + column + x) % 7 !== 3)
    .map(({ row, column }) => <rect key={`${row}-${column}`} className="d-moon" x={x + step * (2 * column + 1)} y={y + 14 + row * 24} width={step} height="11" rx="2" />);
};

/** Ay altında pencereleri yanan firmalar. */
export const Houses = () => (
  <svg viewBox="0 0 420 200" aria-hidden="true">
    <circle className="d-moon" cx="328" cy="36" r="27" />
    <circle className="d-pit" cx="338" cy="30" r="5" />
    <circle className="d-pit" cx="322" cy="46" r="6" />
    {houses.map((house) => (
      <g key={house.x}>
        <path className={house.isPitched ? "d-wall" : "d-wall2"} d={`M${house.x} 200V${house.y}${house.isPitched ? `l${house.width / 2} -16l${house.width / 2} 16` : `h${house.width}`}V200z`} />
        {windowsOf(house)}
      </g>
    ))}
  </svg>
);
