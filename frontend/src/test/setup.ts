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

/** jsdom'da olmayan pencere ve kaydırma işleri. Odağı ve Esc'i tarayıcı yönetir; onlar gerçek tarayıcıda denenir. */
HTMLDialogElement.prototype.showModal = function () { this.open = true; };
HTMLDialogElement.prototype.close = function () {
  this.open = false;
  this.dispatchEvent(new Event("close"));
};
Element.prototype.scrollIntoView = () => undefined;
globalThis.ResizeObserver = class {
  observe() {}
  unobserve() {}
  disconnect() {}
};

afterEach(async () => {
  cleanup();
  await clearSession();
});
