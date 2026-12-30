import type { ClosingItem, ClosingPerson, MonthClosing } from "../api/closings";
import type { MonthMarkState } from "../puantaj/YearBar";
import { jobOf, type Screen } from "./labels";

const idsOf = (items: ClosingItem[]) => new Set(items.flatMap(({ person }) => person?.id ?? []));

/**
 * Üst alanın söyledikleri. Yeni bir veri istemez, listeden sayılır.
 * @property ready Ayı kapanmaya hazır kişi sayısı.
 * @property wholeMonth Kişiye bağlı olmayan engel: ay bitmemiştir ya da çalışan yoktur. O zaman kişi saymak anlamsızdır.
 * @property tallies Kapatmayı durduran işler, türüne göre sayılmış.
 */
export const summarize = ({ state, people, items }: MonthClosing) => {
  const blockers = items.filter(({ isBlocker }) => isBlocker);
  const byJob = new Map<ReturnType<typeof jobOf>, number>();
  for (const item of blockers) byJob.set(jobOf(item), (byJob.get(jobOf(item)) ?? 0) + 1);
  const isReady = state !== "Closed" && blockers.length === 0;
  const mark: MonthMarkState = isReady && state === "Open" ? "Ready" : state;
  return {
    blockers,
    warnings: items.filter(({ isBlocker }) => !isBlocker),
    ready: people - idsOf(blockers).size,
    wholeMonth: blockers.find(({ person }) => !person),
    tallies: [...byJob].map(([{ icon, text, tally }, count]) => ({ icon, text: tally ? `${count} ${tally}` : text })),
    isReady,
    mark,
  };
};

export type JobGroup = { person: ClosingPerson | null; screen?: Screen; items: ClosingItem[] };

/** Aynı kişinin aynı ekranda düzelen işleri tek satırda toplanır; sıra bozulmaz. */
export const groupJobs = (items: ClosingItem[]) => {
  const groups: JobGroup[] = [];
  for (const item of items) {
    const { screen } = jobOf(item);
    const found = groups.find((group) => group.person?.id === item.person?.id && group.screen === screen);
    if (found) found.items.push(item);
    else groups.push({ person: item.person, screen, items: [item] });
  }
  return groups;
};
