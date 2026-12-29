import { ApiError } from "../api/client";
import { parseMoney } from "../ui/money";

const message = "Tutarı 1.250 ya da 1.250,50 gibi yazın.";

/**
 * Kutulardaki tutarların sunucuya giden biçimi; boş kutu `null`.
 * @throws {ApiError} Okunamayan kutu varsa; altında görünür.
 */
export const readAmounts = <T extends string>(texts: Record<T, string>) => {
  const amounts = Object.entries<string>(texts).map(([name, text]) => ({ name, isEmpty: text.trim() === "", amount: parseMoney(text) }));
  const unreadable = amounts.filter(({ isEmpty, amount }) => !isEmpty && amount === null);
  if (unreadable.length > 0) throw new ApiError(400, "Tutar okunamadı.", { errors: Object.fromEntries(unreadable.map(({ name }) => [name, [message]])) });
  return Object.fromEntries(amounts.map(({ name, isEmpty, amount }) => [name, isEmpty ? null : amount])) as Record<T, string | null>;
};
