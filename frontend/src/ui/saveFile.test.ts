import { expect, test, vi } from "vitest";
import { saveFile } from "./saveFile";

test("dosya verilen adla iner, bellekteki kopyası sonra bırakılır", () => {
  vi.useFakeTimers();
  const createObjectURL = vi.fn<(content: Blob) => string>(() => "blob:deneme");
  const revokeObjectURL = vi.fn<(url: string) => void>();
  Object.assign(URL, { createObjectURL, revokeObjectURL });
  const clicked: [string, string][] = [];
  vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function click(this: HTMLAnchorElement) {
    clicked.push([this.href, this.download]);
  });
  const content = new Blob(["icerik"]);

  saveFile(content, "Sözleşme.pdf");

  expect(createObjectURL).toHaveBeenCalledWith(content);
  expect(clicked).toEqual([["blob:deneme", "Sözleşme.pdf"]]);
  expect(revokeObjectURL).not.toHaveBeenCalled();
  vi.runAllTimers();
  expect(revokeObjectURL).toHaveBeenCalledWith("blob:deneme");
  vi.useRealTimers();
});
