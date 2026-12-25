import { saveFile } from "./saveFile";

/** Tarayıcının betik çalıştırmadan gösterdiği türler. Açılan dosya bizim adresimizde sayılır, başka tür açılmaz. */
const VIEWABLE = new Set(["application/pdf", "image/jpeg", "image/png"]);

/** Dosyayı yeni sekmede gösterir; gösterilemeyen türü ya da sekmesi engellenen dosyayı indirir. */
export const openFile = async (load: () => Promise<Blob>, name: string) => {
  // Sekme tıklama anında açılır; dosya indikten sonra açılsaydı tarayıcı onu istenmeyen pencere sayardı.
  const tab = window.open("", "_blank");
  try {
    const content = await load();
    if (tab && VIEWABLE.has(content.type)) {
      // Adres bırakılmaz: kişi açık sekmeden dosyayı kaydedebilir. Sayfa kapanınca tarayıcı kendisi bırakır.
      tab.location.replace(URL.createObjectURL(content));
      return;
    }
    tab?.close();
    saveFile(content, name);
  } catch (error) {
    tab?.close();
    throw error;
  }
};
