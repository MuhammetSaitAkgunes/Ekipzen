import { ApiError } from "../api/client";
import type { DeductionType, GarnishmentCard, GarnishmentInput, GarnishmentStatus } from "../api/garnishments";
import { parseMoney, toMoneyInput } from "../ui/money";

/** İcra yazısının belge kataloğundaki kodu. */
export const LETTER = "wage_attachment";

/** Belge seçiminde: yazı bu formla yüklenecek. */
export const NEW_FILE = "new";

export type Name = keyof GarnishmentCard;
export type Values = Record<Name, string>;

export const deductionTypes: Record<DeductionType, string> = {
  Enforcement: "İcra takibi",
  Alimony: "Nafaka",
  PublicDebt: "Kamu alacağı (vergi, SGK)",
};

export const statuses: Record<GarnishmentStatus, string> = {
  Open: "Açık",
  Suspended: "Durduruldu",
  Closed: "Kapandı",
};

/** Süren nafakanın aylık tutarı, birikmiş nafakanın borcu ve oranı vardır; ikisi karışırsa sunucu reddeder. */
export const amountHints = (deductionType: string) =>
  deductionType === "Alimony"
    ? { debtAmount: "Yalnız birikmiş nafaka. Süren nafakada boş kalır.", rate: "Birikmiş nafakanın kesinti oranı: 1/4 ya da %25.", monthlyAmount: "Süren nafakanın aylık tutarı." }
    : { debtAmount: "48.250,75 gibi.", rate: "Yazıdaki gibi: 1/4 ya da %25.", monthlyAmount: "Yazı her ay sabit tutar istiyorsa." };

const percent = new Intl.NumberFormat("tr-TR", { maximumFractionDigits: 2 });

/** `1/4` → `1/4 (%25)` */
export const formatRate = (rate: string) => {
  const [top = 0, bottom = 1] = rate.split("/").map(Number);
  return `${rate} (%${percent.format((top / bottom) * 100)})`;
};

/** Sunucunun doğrulama hatasındaki alan adı. */
export const serverField = (name: Name) => `Garnishment.${name[0]!.toUpperCase()}${name.slice(1)}`;

export const emptyValues: Values = {
  office: "", fileNumber: "", creditor: "", documentId: "", servedOn: "", deductionType: "", debtAmount: "", rate: "", monthlyAmount: "", status: "Open", closedOn: "",
};

export const toValues = (card: GarnishmentCard) =>
  ({
    ...Object.fromEntries(Object.entries(card).map(([name, value]) => [name, String(value ?? "")])),
    debtAmount: toMoneyInput(card.debtAmount),
    monthlyAmount: toMoneyInput(card.monthlyAmount),
  }) as Values;

/** @throws {ApiError} Tutar okunamıyorsa; kutusunun altında görünür. */
export const toInput = (values: Values): GarnishmentInput => {
  const input = Object.fromEntries(
    Object.entries(values).map(([name, value]) => [name, value.trim() || null]),
  ) as GarnishmentInput;

  const unreadable: Record<string, string[]> = {};
  for (const name of ["debtAmount", "monthlyAmount"] as const) {
    if (input[name] === null) continue;
    input[name] = parseMoney(input[name]);
    if (input[name] === null) unreadable[serverField(name)] = ["Tutarı 48.250,75 gibi yazın; kuruşu virgülle ayırın."];
  }
  if (Object.keys(unreadable).length > 0) throw new ApiError(400, "Tutar okunamadı.", { errors: unreadable });

  // Kapanış tarihinin kutusu yalnız kapanan dosyada görünür; gizli kalan değer gönderilmez.
  return values.status === "Closed" ? input : { ...input, closedOn: null };
};
