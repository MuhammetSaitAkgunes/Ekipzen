import { waitFor } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import { person, sessionOf } from "../test/server";
import { getSession, loadSession, replaceSession, startSession, subscribeSession } from "./session";

const ayse = sessionOf(person("ayse"));

const openTab = async () => {
  vi.resetModules();
  const tab = await import("./session");
  await tab.loadSession();
  return tab;
};

test("yeni açılan sekme oturumu bulur", async () => {
  await startSession(ayse);

  expect((await openTab()).getSession()).toEqual(ayse);
});

test("bir sekmedeki giriş ve çıkış ötekine ulaşır", async () => {
  const other = await openTab();
  const heard = vi.fn<() => void>();
  subscribeSession(heard);

  await other.startSession(ayse);
  await waitFor(() => expect(getSession()).toEqual(ayse));
  await other.clearSession();
  await waitFor(() => expect(getSession()).toBeNull());

  expect(heard).toHaveBeenCalledTimes(2);
});

test("geri tuşuyla dönen sayfa oturumu yeniden okur", async () => {
  const other = await openTab();
  await startSession(ayse);
  vi.spyOn(BroadcastChannel.prototype, "postMessage").mockImplementation(() => undefined);
  await other.clearSession();
  expect(getSession()).toEqual(ayse);

  window.dispatchEvent(Object.assign(new Event("pageshow"), { persisted: true }));

  await waitFor(() => expect(getSession()).toBeNull());
});

test("eski token'la gelen değişiklik yeni oturuma dokunmaz", async () => {
  await startSession(ayse);

  await replaceSession("baska-token", null);

  expect(getSession()).toEqual(ayse);
});

test("tarayıcı saklamaya izin vermezse oturum sekmede yaşar", async () => {
  vi.spyOn(IDBDatabase.prototype, "transaction").mockImplementation(() => { throw new Error("izin yok"); });

  await startSession(ayse);

  expect(await loadSession()).toEqual(ayse);
});
