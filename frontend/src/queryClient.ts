import { QueryClient } from "@tanstack/react-query";
import { ApiError, isOutcomeUnknown } from "./api/client";

const MAX_RETRIES = 2;

/** Veritabanı, aynı anda gelen iki işlemden birini geri aldı; okuma yinelenince tamamlanır. Kayda bağlı çakışmanın kodu vardır. */
const isRolledBack = ({ status, code }: ApiError) => status === 409 && code === undefined;

/** Yalnız okumalar içindir. Öteki 4xx yinelenmez: aynı istek aynı yanıtı alır, kişi boşuna bekler. */
const shouldRetry = (failures: number, error: Error) =>
  failures < MAX_RETRIES && error instanceof ApiError && (isOutcomeUnknown(error) || isRolledBack(error));

export const createQueryClient = () =>
  new QueryClient({
    defaultOptions: {
      // Çevrimdışıyken beklemek yerine denenir ve hata gösterilir.
      queries: { staleTime: 30_000, retry: shouldRetry, networkMode: "always" },
    },
  });
