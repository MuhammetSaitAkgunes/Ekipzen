const format = new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "long", year: "numeric", timeZone: "UTC" });

/** `2026-01-05` → `5 Ocak 2026`. Saat taşımaz; tarayıcının saat dilimi günü kaydırmamalı. */
export const formatDate = (iso: string) => format.format(new Date(`${iso}T00:00:00Z`));
