import { beforeEach, expect, test, vi } from "vitest";
import { openFile } from "./openFile";

const tab = { location: { replace: vi.fn<(url: string) => void>() }, close: vi.fn<() => void>() };
const saved: string[] = [];

beforeEach(() => {
  saved.length = 0;
  Object.assign(URL, { createObjectURL: () => "blob:deneme", revokeObjectURL: () => undefined });
  vi.spyOn(window, "open").mockReturnValue(tab as unknown as Window);
  vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function click(this: HTMLAnchorElement) {
    saved.push(this.download);
  });
  tab.location.replace.mockClear();
  tab.close.mockClear();
});

test("gösterilebilen dosya, tıklama anında açılan sekmede görünür", async () => {
  const load = vi.fn<() => Promise<Blob>>(async () => {
    expect(window.open).toHaveBeenCalledOnce();
    return new Blob([], { type: "application/pdf" });
  });

  await openFile(load, "rapor.pdf");

  expect(tab.location.replace).toHaveBeenCalledWith("blob:deneme");
  expect(saved).toEqual([]);
});

test.each(["text/html", "image/svg+xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.document"])(
  "%s sekmede açılmaz, iner",
  async (type) => {
    await openFile(async () => new Blob([], { type }), "dosya");

    expect(tab.location.replace).not.toHaveBeenCalled();
    expect(tab.close).toHaveBeenCalledOnce();
    expect(saved).toEqual(["dosya"]);
  },
);

test("sekmesi engellenen dosya iner", async () => {
  vi.spyOn(window, "open").mockReturnValue(null);

  await openFile(async () => new Blob([], { type: "application/pdf" }), "rapor.pdf");

  expect(saved).toEqual(["rapor.pdf"]);
});

test("dosya okunamazsa boş sekme kalmaz", async () => {
  await expect(openFile(async () => { throw new Error("okunamadı"); }, "rapor.pdf")).rejects.toThrow("okunamadı");

  expect(tab.close).toHaveBeenCalledOnce();
});
