const format = new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "long", year: "numeric", timeZone: "UTC" });

/** `2026-01-05` → `5 Ocak 2026`. Saat taşımaz; tarayıcının saat dilimi günü kaydırmamalı. */
export const formatDate = (iso: string) => format.format(new Date(`${iso}T00:00:00Z`));

const short = new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "short", timeZone: "UTC" });

/** `2026-11-12` → `12 Kas`. Yılı sayfanın kendisinden bellidir. */
export const formatShortDate = (iso: string) => short.format(new Date(`${iso}T00:00:00Z`));

const localDay = new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "long", year: "numeric", timeZone: "Europe/Istanbul" });
const isoDay = new Intl.DateTimeFormat("sv-SE", { timeZone: "Europe/Istanbul" });

/** Saatli bir anın Türkiye'deki günü. */
export const formatDay = (instant: string) => localDay.format(new Date(instant));

const shortLocal = new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "short", timeZone: "Europe/Istanbul" });

/** Anın Türkiye'deki günü, kısa: `28 Ara`. */
export const formatShortDay = (instant: string) => shortLocal.format(new Date(instant));

const localMoment = new Intl.DateTimeFormat("tr-TR", { dateStyle: "long", timeStyle: "short", timeZone: "Europe/Istanbul" });

/** Anın Türkiye'deki günü ve saati. */
export const formatMoment = (instant: string) => localMoment.format(new Date(instant));

/** Türkiye'de bugün, `2026-01-05` biçiminde. */
export const today = () => isoDay.format(new Date());

/** Yıl dönümü. 29 Şubat, artık olmayan yılda 28 Şubat'a düşer; sunucu da böyle sayar. */
export const addYears = (iso: string, years: number) => {
  const shifted = `${Number(iso.slice(0, 4)) + years}${iso.slice(4)}`;
  return shifted.endsWith("-02-29") && new Date(`${shifted}T00:00:00Z`).getUTCMonth() !== 1 ? `${shifted.slice(0, 8)}28` : shifted;
};

const DAY = 86_400_000;

/** İki gün arasındaki gün sayısı. */
export const daysBetween = (from: string, to: string) => (Date.parse(to) - Date.parse(from)) / DAY;
