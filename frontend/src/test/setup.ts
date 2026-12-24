import "@testing-library/jest-dom/vitest";
import "fake-indexeddb/auto";
import { cleanup } from "@testing-library/react";
import { afterEach, vi } from "vitest";
import { clearSession } from "../api/session";

/** jsdom'da olmayan navigator.locks: aynı adı isteyenler sıraya girer. */
const queues = new Map<string, Promise<unknown>>();
vi.stubGlobal("navigator", Object.assign(navigator, {
  locks: {
    request: (name: string, work: () => Promise<unknown>) => {
      const turn = (queues.get(name) ?? Promise.resolve()).then(work);
      queues.set(name, turn.catch(() => undefined));
      return turn;
    },
  },
}));

afterEach(async () => {
  cleanup();
  await clearSession();
});
