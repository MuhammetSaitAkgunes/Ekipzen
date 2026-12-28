import { expect, test, vi } from "vitest";
import { preparePhoto } from "./photo";

const photo = (name = "IMG_1.HEIC", type = "image/heic") => new File(["ham"], name, { type });

test("büyük fotoğraf küçülür ve JPEG olur", async () => {
  vi.stubGlobal("createImageBitmap", async () => ({ width: 4800, height: 3600, close: vi.fn<() => void>() }));
  vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue({ fillRect: vi.fn<() => void>(), drawImage: vi.fn<() => void>() } as never);
  const sizes: number[] = [];
  vi.spyOn(HTMLCanvasElement.prototype, "toBlob").mockImplementation(function (this: HTMLCanvasElement, done) {
    sizes.push(this.width, this.height);
    done(new Blob(["kucuk"], { type: "image/jpeg" }));
  });

  const prepared = await preparePhoto(photo());

  expect(sizes).toEqual([2400, 1800]);
  expect([prepared.name, prepared.type]).toEqual(["IMG_1.jpg", "image/jpeg"]);
});

test("çizilemeyen fotoğraf ve PDF olduğu gibi gider", async () => {
  vi.stubGlobal("createImageBitmap", async () => { throw new Error("tanınmadı"); });
  const pdf = photo("rapor.pdf", "application/pdf");
  const unknown = photo();

  expect(await preparePhoto(unknown)).toBe(unknown);
  expect(await preparePhoto(pdf)).toBe(pdf);
});
