/** Bellekteki dosyayı tarayıcının indirme klasörüne kaydeder. */
export const saveFile = (content: Blob, name: string) => {
  const url = URL.createObjectURL(content);
  const link = document.createElement("a");
  link.href = url;
  link.download = name;
  link.click();
  // Hemen bırakılırsa bazı tarayıcılar indirmeyi başlatamıyor.
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
};
