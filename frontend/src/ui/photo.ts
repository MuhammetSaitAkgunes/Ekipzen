/** Yazısı okunur kalan, telefon bağlantısında da çabuk giden ölçü. */
const LONGEST_SIDE = 2400;
const QUALITY = 0.85;

/**
 * Fotoğrafı yeniden çizer: büyüğü küçülür, içindeki konum ve cihaz bilgisi gitmez. Çizilemeyen dosya olduğu gibi döner;
 * kabul edilip edilmeyeceğine sunucu karar verir.
 */
export const preparePhoto = async (file: File): Promise<File> => {
  if (!file.type.startsWith("image/")) return file;
  try {
    const picture = await createImageBitmap(file);
    const scale = Math.min(1, LONGEST_SIDE / Math.max(picture.width, picture.height));
    const canvas = document.createElement("canvas");
    canvas.width = Math.round(picture.width * scale);
    canvas.height = Math.round(picture.height * scale);
    const context = canvas.getContext("2d")!;
    // JPEG saydamlık taşımaz; saydam yer siyah değil beyaz çıksın.
    context.fillStyle = "#fff";
    context.fillRect(0, 0, canvas.width, canvas.height);
    context.drawImage(picture, 0, 0, canvas.width, canvas.height);
    picture.close();
    const content = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, "image/jpeg", QUALITY));
    return content ? new File([content], `${file.name.replace(/\.[^.]*$/, "") || "fotograf"}.jpg`, { type: "image/jpeg" }) : file;
  } catch {
    return file;
  }
};
