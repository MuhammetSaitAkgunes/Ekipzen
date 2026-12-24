import { QueryClient } from "@tanstack/react-query";
import { ApiError } from "./api/client";

const MAX_RETRIES = 2;

/** 4xx yinelenmez: aynı istek aynı yanıtı alır, kişi boşuna bekler. */
const shouldRetry = (failures: number, error: Error) =>
  failures < MAX_RETRIES && error instanceof ApiError && (error.status === 0 || error.status >= 500);

export const createQueryClient = () =>
  new QueryClient({
    defaultOptions: {
      // Çevrimdışıyken beklemek yerine denenir ve hata gösterilir.
      queries: { staleTime: 30_000, retry: shouldRetry, networkMode: "always" },
    },
  });
