const format = new Intl.NumberFormat("tr-TR", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export const formatMoney = (amount: number) => `${format.format(amount)} TL`;

/** Kutuya yazıldığı biçim: `48.250,75`. */
export const toMoneyInput = (amount: number | null) => (amount === null ? "" : format.format(amount));

/**
 * Kutudaki tutarın sunucuya giden biçimi (`48250.75`). Sayıya çevrilmez; ondalık hatası kuruşu değiştirmesin.
 * Yanlış yazılan `null` döner: `1234.56` binlik mi kuruş mu belli olmadığı için kabul edilmez.
 */
export const parseMoney = (text: string) => {
  const amount = text.replace(/\s|TL|₺/gi, "");
  return /^(\d+|\d{1,3}(\.\d{3})+)(,\d{1,2})?$/.test(amount) ? amount.replaceAll(".", "").replace(",", ".") : null;
};
