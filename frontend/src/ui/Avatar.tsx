/** `Ayşe Yılmaz` → `AY`; tek sözcükse ilk iki harfi. */
const initialsOf = (name: string) => {
  const [first = "", second] = name.split(/\s+/).filter((word) => /^\p{L}/u.test(word));
  return (second ? first.charAt(0) + second.charAt(0) : first.slice(0, 2)).toLocaleUpperCase("tr-TR");
};

const TONES = 4;

/** Aynı ad her ekranda aynı renkte görünür. */
const toneOf = (name: string) => [...name].reduce((sum, letter) => sum + letter.codePointAt(0)!, 0) % TONES + 1;

type Look = "small" | "firm" | "large";
const looks: Record<Look, string> = { small: "ez-ava--s", firm: "ez-ava--s ez-ava--firm", large: "ez-ava--xl" };

/** Adın baş harfleri. Ad yanında yazdığı için ekran okuyucu atlar. */
export const Avatar = ({ name, look }: { name: string; look?: Look }) => (
  <span className={["ez-ava", `ez-ava--${toneOf(name)}`, look && looks[look]].filter(Boolean).join(" ")} aria-hidden="true">{initialsOf(name)}</span>
);
