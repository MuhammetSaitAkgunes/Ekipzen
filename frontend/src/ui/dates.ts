const format = new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "long", year: "numeric", timeZone: "UTC" });

/** `2026-01-05` → `5 Ocak 2026`. Saat taşımaz; tarayıcının saat dilimi günü kaydırmamalı. */
export const formatDate = (iso: string) => format.format(new Date(`${iso}T00:00:00Z`));

const localDay = new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "long", year: "numeric", timeZone: "Europe/Istanbul" });
const isoDay = new Intl.DateTimeFormat("sv-SE", { timeZone: "Europe/Istanbul" });

/** Saatli bir anın Türkiye'deki günü. */
export const formatDay = (instant: string) => localDay.format(new Date(instant));

const localMoment = new Intl.DateTimeFormat("tr-TR", { dateStyle: "long", timeStyle: "short", timeZone: "Europe/Istanbul" });

/** Anın Türkiye'deki günü ve saati. */
export const formatMoment = (instant: string) => localMoment.format(new Date(instant));

/** Türkiye'de bugün, `2026-01-05` biçiminde. */
export const today = () => isoDay.format(new Date());
