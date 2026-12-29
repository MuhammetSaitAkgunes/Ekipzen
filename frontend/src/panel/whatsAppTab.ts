/**
 * WhatsApp'ın açılacağı sekme. Tarayıcı yalnız tıklama anında açılan sekmeye izin verir, sunucunun yanıtından sonrakini
 * engeller; bu yüzden sekme tıklanınca boş açılır, bağlantı gelince oraya gidilir.
 */
export function openTab() {
  const tab = window.open("", "_blank");
  if (!tab) return null;
  tab.document.title = "WhatsApp";
  tab.document.body.textContent = "WhatsApp birazdan burada açılacak.";
  // Açılacak site bu sekmeden Ekipzen'in sekmesine uzanamasın.
  tab.opener = null;
  return {
    /** @returns Kişi sekmeyi bu arada kapattıysa `false`. */
    go: (address: string) => {
      if (tab.closed) return false;
      tab.location.replace(address);
      return true;
    },
    close: () => tab.close(),
  };
}
